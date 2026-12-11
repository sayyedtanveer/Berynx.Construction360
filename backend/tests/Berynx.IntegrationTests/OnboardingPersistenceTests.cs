using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using Berynx.Api.Masters;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.Gst;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Gst;
using Berynx.Infrastructure.Masters;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;

namespace Berynx.IntegrationTests;

public sealed class OnboardingPersistenceTests
{
    private sealed class MasterFixtureAccess(BerynxDbContext db, Scope scope, M02User actor) : IMasterService
    {
        private readonly M03MasterService audit = new(db, null!, scope, new HttpContextAccessor(), new OnboardingStore(db, scope));

        public Task<M02User> Require(string permission, CancellationToken ct) => Task.FromResult(actor);
        public Task RequireTenantWide(M02User user, string permission, CancellationToken ct) => Task.CompletedTask;
        public Task RequireBranch(M02User user, string permission, Guid? branch, Guid? plant, CancellationToken ct) =>
            Task.CompletedTask;
        public Task<bool> HasPermission(Guid user, string permission, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> HasTenantWidePermission(Guid user, string permission, CancellationToken ct) => throw new NotSupportedException();
        public void Audit(M02User user, string action, string entityType, Guid entityId, object? before, object? after, string? reason = null) =>
            audit.Audit(user, action, entityType, entityId, before, after, reason);
        public Task<M03ResolvedPrice> ResolvePrice(Guid customer, Guid product, DateOnly date, CancellationToken ct,
            decimal? rate = null, string priceBasis = "ExPlant") => throw new NotSupportedException();
        public Task<M03ResolvedTaxRate> ResolveTaxRate(Guid product, string? category, DateOnly date,
            string? seller, string? buyer, string? place, CancellationToken ct) => throw new NotSupportedException();
        public Task<M03RmcRateCard> ResolveRmc(Guid product, string grade, string slump, string admixture,
            string pump, DateOnly date, CancellationToken ct, string priceBasis = "ExPlant") => throw new NotSupportedException();
    }

    private sealed record Scope(Guid TenantId):ICurrentTenantContext;
    private sealed record BranchScope(Guid Allowed):IBranchAccess
    {
        public void RequireBranch(Guid id){if(id!=Allowed)throw new UnauthorizedAccessException();}
    }
    private sealed class FilingAccess : ITenantModuleAccess
    {
        public Task<IReadOnlyList<(string ScopeType, Guid? ScopeId)>> Scopes(
            Guid userId, string permissionCode, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<(string ScopeType, Guid? ScopeId)>>([("All", null)]);

        public Task<M02User> CurrentUser(CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task Require(string moduleCode, string permissionCode, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> CanAccess(string moduleCode, Guid userId, string permissionCode, Guid? branchId, Guid? plantId,
            Guid? ownerId, CancellationToken cancellationToken = default, bool write = true) => throw new NotSupportedException();
        public Task RequireModule(string moduleCode, bool write = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
    private readonly Scope first=new(Guid.NewGuid());
    private readonly Scope other=new(Guid.NewGuid());
    private readonly Guid branch=Guid.NewGuid();
    private readonly Guid otherBranch=Guid.NewGuid();
    private readonly string schema="m01_test_"+Guid.NewGuid().ToString("N");
    private DbContextOptions<BerynxDbContext> options=null!;
    private string? connection;
    private BerynxDbContext Open(Scope scope)=>new(options,scope);

    [OneTimeSetUp] public async Task Prepare()
    {
        var value=Environment.GetEnvironmentVariable("BERYNX_TEST_POSTGRES");
        if(string.IsNullOrWhiteSpace(value))Assert.Ignore("Set BERYNX_TEST_POSTGRES to a disposable local integration database.");
        var config=new NpgsqlConnectionStringBuilder(value);
        if(config.Host is not ("localhost" or "127.0.0.1" or "::1") || config.Database?.EndsWith("_test")!=true)
            throw new InvalidOperationException("Integration fixture requires a localhost database whose name ends in _test.");
        await using var conn=new NpgsqlConnection(value);await conn.OpenAsync();
        await using var create=new NpgsqlCommand("CREATE SCHEMA "+schema,conn);await create.ExecuteNonQueryAsync();
        connection=value;config.SearchPath=schema;
        options=new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(config.ConnectionString).Options;
        await using var db=Open(first);await db.Database.MigrateAsync();
        var setup=new Setup {StartMonth=4,SkipInvite=true,Limits=new(10,50000,100,100),
            Company=new("Test","","AAPFU0939F","Test",null,null,false,false,false,null),
            Registrations=["27AAPFU0939F1ZV"],Branches=[new(branch,"Site","Test","27AAPFU0939F1ZV"),new(otherBranch,"Other site","Test","27AAPFU0939F1ZV")],
            Accounts=[new("Till","Cash",null)],Taxes=[new("Test",0,"unit")],
            Series=SetupRules.Documents.SelectMany(d=>new[]{branch,otherBranch}.Select(id=>new Series(id,d,"",id==branch?"A":"B","{BRANCH}{FY}/{SEQ:4}"))).ToList()};
        db.Add(new Tenant {TenantId=first.TenantId,Name="Test",Configuration=OnboardingStore.Encode(setup)});
        await db.SaveChangesAsync();
    }
    [OneTimeTearDown] public async Task Cleanup()
    {
        if(connection==null)return;
        await using var conn=new NpgsqlConnection(connection);await conn.OpenAsync();
        await using var drop=new NpgsqlCommand("DROP SCHEMA "+schema+" CASCADE",conn);await drop.ExecuteNonQueryAsync();
    }
    [Test]
    public async Task ManualAndImportedProductsUseOneSequenceAndKeepIssuedCodes()
    {
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var protector = new EphemeralDataProtectionProvider();
        await using var db = Open(first);
        var access = new MasterFixtureAccess(db, first, actor);
        var store = new EfMastersWriteStore(db, access, null!, null!, protector, new OnboardingStore(db, first));
        var commands = new FleetCommercialImportCommandHandlers(access, store);
        const string unit = "REF";
        db.Add(new M03Unit { TenantId = first.TenantId, UnitCode = unit, Name = "Reference fixture", Symbol = unit });
        await db.SaveChangesAsync();

        var request = new ProductWrite(null, "Manual reference product", "Cement", "2523", unit, "{}", "", false, 0);
        await store.CreateProduct(actor, request, default);
        var manualProduct = await db.Set<M03Product>().SingleAsync(product => product.Name == request.Name);
        Assert.That(async () => await store.UpdateProduct(actor, manualProduct.ProductId,
            request with { Code = "DIFFERENT", Version = manualProduct.Version }, default),
            Throws.TypeOf<ValidationException>().With.Message.EqualTo("The product code cannot be changed."));

        var csv = System.Text.Encoding.UTF8.GetBytes(
            "code,name,category,hsnCode,baseUnitCode\r\n,Imported reference product,Cement,2523,REF\r\n");
        async Task<Guid> Preview()
        {
            using var stream = new MemoryStream(csv);
            var preview = JsonSerializer.SerializeToElement(await commands.Handle(
                new PreviewImportCommand("products", new("products.csv", csv.Length, stream)), default));
            return preview.GetProperty("BatchId").GetGuid();
        }

        var batchId = await Preview();
        await commands.Handle(new ConfirmImportCommand(batchId, new("skip")), default);
        var replay = JsonSerializer.SerializeToElement(await commands.Handle(
            new ConfirmImportCommand(batchId, new("skip")), default));
        await commands.Handle(new ConfirmImportCommand(await Preview(), new("skip")), default);

        await using var verify = Open(first);
        var imported = await verify.Set<M03Product>().SingleAsync(product => product.Name == "Imported reference product");
        Assert.Multiple(() =>
        {
            Assert.That(manualProduct.Code, Does.Match("^PRD-[0-9]{4}-[0-9]{6,}$"));
            Assert.That(imported.Code, Does.Match("^PRD-[0-9]{4}-[0-9]{6,}$").And.Not.EqualTo(manualProduct.Code));
            Assert.That(replay.GetProperty("created").GetInt32(), Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ProductWorkbookUpdatesOnceKeepsIdentityAndRejectsStaleCopies()
    {
        var productId = Guid.NewGuid();
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var protector = new EphemeralDataProtectionProvider();
        FleetCommercialImportCommandHandlers Commands(BerynxDbContext db)
        {
            var access = new MasterFixtureAccess(db, first, actor);
            return new(access, new EfMastersWriteStore(db, access, null!, null!, protector, new OnboardingStore(db, first)));
        }

        byte[] exported;
        await using (var db = Open(first))
        {
            db.Add(new M03Unit { TenantId = first.TenantId, UnitCode = "EDT", Name = "Edit fixture unit", Symbol = "EDT" });
            db.Add(new M03Product
            {
                TenantId = first.TenantId, ProductId = productId, Code = "EDIT-FIXTURE",
                Name = "Original name", QualityReference = "Original reference", BaseUnitCode = "EDT", HsnCode = "2523",
                Category = "Cement", UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
            exported = (await Commands(db).Handle(new ExportProductEditsCommand("EDIT-FIXTURE"), default)).Content;
        }

        using var edited = new MemoryStream();
        await edited.WriteAsync(exported);
        edited.Position = 0;
        using (var workbook = new ZipArchive(edited, ZipArchiveMode.Update, leaveOpen: true))
        {
            var worksheet = workbook.GetEntry("xl/worksheets/sheet1.xml")!;
            XDocument data;
            using (var stream = worksheet.Open()) data = XDocument.Load(stream);
            var ns = data.Root!.Name.Namespace;
            data.Descendants(ns + "c").Single(cell => (string?)cell.Attribute("r") == "B2")
                .Descendants(ns + "t").Single().Value = "Edited name";
            worksheet.Delete();
            using var target = workbook.CreateEntry("xl/worksheets/sheet1.xml").Open();
            data.Save(target);
        }
        async Task<JsonElement> Preview(FleetCommercialImportCommandHandlers commands)
        {
            edited.Position = 0;
            return JsonSerializer.SerializeToElement(await commands.Handle(
                new PreviewImportCommand("product-edits", new("edit.xlsx", edited.Length, edited)), default));
        }

        Guid batchId;
        await using (var db = Open(first))
        {
            var preview = await Preview(Commands(db));
            Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(1));
            Assert.That(preview.GetProperty("productChanges").GetArrayLength(), Is.EqualTo(1));
            batchId = preview.GetProperty("BatchId").GetGuid();
        }
        var confirm = new ConfirmImportCommand(batchId, new("edit"));
        await using (var db = Open(first))
        {
            var result = JsonSerializer.SerializeToElement(await Commands(db).Handle(confirm, default));
            Assert.That(result.GetProperty("updated").GetInt32(), Is.EqualTo(1));
        }
        await using (var db = Open(first))
        {
            var commands = Commands(db);
            var replay = JsonSerializer.SerializeToElement(await commands.Handle(confirm, default));
            Assert.That(replay.GetProperty("updated").GetInt32(), Is.EqualTo(1));
            var product = await db.Set<M03Product>().SingleAsync(row => row.ProductId == productId);
            Assert.That(product.Name, Is.EqualTo("Edited name"));
            Assert.That(product.Code, Is.EqualTo("EDIT-FIXTURE"));
            Assert.That(product.QualityReference, Is.EqualTo("Original reference"));
            Assert.That(await db.Set<M02AuditEvent>().CountAsync(row =>
                row.EntityId == productId && row.Action == "ImportUpdate"), Is.EqualTo(1));
            var stale = await Preview(commands);
            Assert.That(stale.GetProperty("validRows").GetInt32(), Is.Zero);
            Assert.That(stale.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(1));
        }
        await using (var db = Open(first))
            await Commands(db).Handle(new UndoImportCommand(batchId), default);
        await using (var db = Open(first))
            Assert.That((await db.Set<M03Product>().SingleAsync(row => row.ProductId == productId)).Name,
                Is.EqualTo("Original name"));
    }

    [Test]
    public async Task FleetImportsResolveLinksAndGuardUndoInDependencyOrder()
    {
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var protector = new EphemeralDataProtectionProvider();
        FleetCommercialImportCommandHandlers Commands(BerynxDbContext db)
        {
            var access = new MasterFixtureAccess(db, first, actor);
            return new(access, new EfMastersWriteStore(db, access, null!, null!, protector, new OnboardingStore(db, first)));
        }

        await using (var db = Open(first))
        {
            db.Add(new M03Unit { TenantId = first.TenantId, UnitCode = "FLEET", Name = "Fleet unit", Symbol = "f" });
            await db.SaveChangesAsync();
        }

        async Task<Guid> Import(string type, string content)
        {
            Guid batchId;
            await using (var db = Open(first))
            {
                using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(content));
                var preview = JsonSerializer.SerializeToElement(await Commands(db).Handle(
                    new PreviewImportCommand(type, new("fleet.csv", data.Length, data)), default));
                Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(1), preview.ToString());
                batchId = preview.GetProperty("BatchId").GetGuid();
            }
            var confirm = new ConfirmImportCommand(batchId, new("skip"));
            await using (var db = Open(first))
                Assert.That(JsonSerializer.SerializeToElement(await Commands(db).Handle(confirm, default))
                    .GetProperty("created").GetInt32(), Is.EqualTo(1));
            await using (var db = Open(first))
                Assert.That(JsonSerializer.SerializeToElement(await Commands(db).Handle(confirm, default))
                    .GetProperty("created").GetInt32(), Is.EqualTo(1));
            return batchId;
        }

        var transporter = await Import("transporters", "legalName,city\nFixture Transport,Fleet City");
        var vehicle = await Import("vehicles", "registrationNumber,type,capacity,capacityUnitCode,ownership,transporter\n" +
            "MH01FL0001,Mixer,6,FLEET,Hired,Fixture Transport");
        var driver = await Import("drivers", "name,mobile,licenceNumber,licenceExpiresOn,vehicleRegistration\n" +
            "Fleet Driver,+919800000001,TEST-FLEET-DL,2030-01-01,MH01FL0001");
        var equipment = await Import("equipment", "name,equipmentType,pumpType,owner\nFixture Pump,Pump,Line,Fixture Transport");
        await using (var db = Open(first))
        {
            var party = await db.Set<M03Party>().SingleAsync(row => row.LegalName == "Fixture Transport");
            var asset = await db.Set<M03Vehicle>().SingleAsync(row => row.RegistrationNumber == "MH01FL0001");
            Assert.That(asset.TransporterPartyId, Is.EqualTo(party.PartyId));
            Assert.That((await db.Set<M03Driver>().SingleAsync(row => row.LicenceNumber == "TEST-FLEET-DL")).VehicleId,
                Is.EqualTo(asset.VehicleId));
            Assert.That((await db.Set<M03Equipment>().SingleAsync(row => row.Name == "Fixture Pump")).OwnerPartyId,
                Is.EqualTo(party.PartyId));
            await Assert.ThrowsAsync<System.ComponentModel.DataAnnotations.ValidationException>(() =>
                Commands(db).Handle(new UndoImportCommand(vehicle), default));
        }
        foreach (var batch in new[] { driver, vehicle, equipment, transporter })
        {
            await using var db = Open(first);
            await Commands(db).Handle(new UndoImportCommand(batch), default);
        }
        await using (var db = Open(first))
        {
            Assert.That((await db.Set<M03Party>().SingleAsync(row => row.LegalName == "Fixture Transport")).IsActive, Is.False);
            Assert.That((await db.Set<M03Equipment>().SingleAsync(row => row.Name == "Fixture Pump")).IsActive, Is.False);
        }
    }

    [Test]
    public async Task PaymentTermImportSkipsExistingRowsAndRetainsAuditOnReplayAndUndo()
    {
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var protector = new EphemeralDataProtectionProvider();
        FleetCommercialImportCommandHandlers Commands(BerynxDbContext db)
        {
            var access = new MasterFixtureAccess(db, first, actor);
            return new(access, new EfMastersWriteStore(db, access, null!, null!, protector, new OnboardingStore(db, first)));
        }

        Guid batchId;
        await using (var db = Open(first))
        {
            var commands = Commands(db);
            db.Add(new M03PaymentTerm { PaymentTermId = Guid.NewGuid(), TenantId = first.TenantId, Name = "Fixture immediate" });
            await db.SaveChangesAsync();
            using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                "name,dueDays\nFixture Net 30,30\nFixture Immediate,90\nInvalid,-1"));
            var preview = JsonSerializer.SerializeToElement(await commands.Handle(
                new PreviewImportCommand("payment-terms", new("payment-terms.csv", data.Length, data)), default));
            Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(2));
            Assert.That(preview.GetProperty("duplicateWarnings").GetArrayLength(), Is.EqualTo(1));
            Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(1));
            batchId = preview.GetProperty("BatchId").GetGuid();
        }
        var confirm = new ConfirmImportCommand(batchId, new("skip"));
        await using (var db = Open(first))
        {
            var result = JsonSerializer.SerializeToElement(await Commands(db).Handle(confirm, default));
            Assert.That(result.GetProperty("created").GetInt32(), Is.EqualTo(1));
            Assert.That(result.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
        }
        await using (var db = Open(first))
        {
            var commands = Commands(db);
            var result = JsonSerializer.SerializeToElement(await commands.Handle(confirm, default));
            Assert.That(result.GetProperty("created").GetInt32(), Is.EqualTo(1));
            var term = await db.Set<M03PaymentTerm>().SingleAsync(row => row.Name == "Fixture Net 30");
            Assert.That(term.DueDays, Is.EqualTo(30));
            Assert.That(await db.Set<M02AuditEvent>().CountAsync(row =>
                row.EntityId == term.PaymentTermId && row.Action == "ImportCreate"), Is.EqualTo(1));
            await commands.Handle(new UndoImportCommand(batchId), default);
        }
        await using (var db = Open(first))
        {
            Assert.That((await db.Set<M03PaymentTerm>().SingleAsync(row => row.Name == "Fixture Net 30")).IsActive, Is.False);
            Assert.That((await db.Set<M03PaymentTerm>().SingleAsync(row => row.Name == "Fixture immediate")).DueDays, Is.Zero);
        }
    }

    [Test]
    public async Task UnitImportNormalizesCodesAndCannotUndoAUnitUsedByAProduct()
    {
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var protector = new EphemeralDataProtectionProvider();
        FleetCommercialImportCommandHandlers Commands(BerynxDbContext db)
        {
            var access = new MasterFixtureAccess(db, first, actor);
            return new(access, new EfMastersWriteStore(db, access, null!, null!, protector, new OnboardingStore(db, first)));
        }

        Guid batchId;
        await using (var db = Open(first))
        {
            var commands = Commands(db);
            using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                "unitCode,name,symbol\nimportea,Fixture Each,ea\nIMPORTEA,Repeated,other"));
            var preview = JsonSerializer.SerializeToElement(await commands.Handle(
                new PreviewImportCommand("units", new("units.csv", data.Length, data)), default));
            Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(1));
            Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(1));
            batchId = preview.GetProperty("BatchId").GetGuid();
            var confirmation = JsonSerializer.SerializeToElement(
                await commands.Handle(new ConfirmImportCommand(batchId, new("skip")), default));
            Assert.That(confirmation.GetProperty("created").GetInt32(), Is.EqualTo(1));
        }
        await using (var db = Open(first))
        {
            db.Add(new M03Product
            {
                TenantId = first.TenantId, ProductId = Guid.NewGuid(), Code = "UNIT-IMPORT-FIXTURE",
                Name = "Fixture product", BaseUnitCode = "IMPORTEA", HsnCode = "2523",
                Category = "Cement", UpdatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
            await Assert.ThatAsync(async () =>
            {
                await Commands(db).Handle(new UndoImportCommand(batchId), default);
            }, Throws.TypeOf<ValidationException>());
        }
        await using (var db = Open(first))
        {
            var unit = await db.Set<M03Unit>().SingleAsync(row => row.UnitCode == "IMPORTEA");
            Assert.That(unit.Name, Is.EqualTo("Fixture Each"));
            Assert.That(unit.IsActive, Is.True);
            Assert.That((await db.Set<M03ImportBatch>().SingleAsync(batch => batch.BatchId == batchId)).Status, Is.EqualTo("Confirmed"));
        }
    }

    [Test]
    public async Task ConversionImportRejectsInactiveUnitsAndTreatsReversedPairsAsDuplicates()
    {
        await using var db = Open(first);
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var access = new MasterFixtureAccess(db, first, actor);
        var commands = new FleetCommercialImportCommandHandlers(access,
            new EfMastersWriteStore(db, access, null!, null!, new EphemeralDataProtectionProvider(),
                new OnboardingStore(db, first)));
        db.AddRange(
            new M03Unit { TenantId = first.TenantId, UnitCode = "IMPBOX", Name = "Fixture Box", Symbol = "box" },
            new M03Unit { TenantId = first.TenantId, UnitCode = "IMPPC", Name = "Fixture Piece", Symbol = "pc" },
            new M03Unit { TenantId = first.TenantId, UnitCode = "IMPOLD", Name = "Inactive", Symbol = "old", IsActive = false });
        await db.SaveChangesAsync();
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "fromUnitCode,toUnitCode,factor\nIMPPC,IMPBOX,0.1\nIMPBOX,IMPPC,10\nIMPOLD,IMPPC,1"));
        var preview = JsonSerializer.SerializeToElement(await commands.Handle(
            new PreviewImportCommand("unit-conversions", new("unit-conversions.csv", data.Length, data)), default));
        Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(1));
        Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(2));
        var batchId = preview.GetProperty("BatchId").GetGuid();
        await commands.Handle(new ConfirmImportCommand(batchId, new("skip")), default);
        var conversion = await db.Set<M03UnitConversion>().SingleAsync(row => row.FromUnitCode == "IMPBOX" && row.ToUnitCode == "IMPPC");
        Assert.That(conversion.ToUnitsPerFromUnit, Is.EqualTo(10m));
        await commands.Handle(new UndoImportCommand(batchId), default);
        Assert.That(conversion.IsActive, Is.False);
    }

    [Test]
    public async Task ChargeTypeImportPreservesExistingLedgerMappingsAndRejectsExcessRatePrecision()
    {
        await using var db = Open(first);
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var access = new MasterFixtureAccess(db, first, actor);
        var commands = new FleetCommercialImportCommandHandlers(access,
            new EfMastersWriteStore(db, access, null!, null!, new EphemeralDataProtectionProvider(),
                new OnboardingStore(db, first)));
        var existing = new M03ChargeType
        {
            TenantId = first.TenantId, ChargeTypeId = Guid.NewGuid(), Code = "IMP-FREIGHT",
            Name = "Original freight", LedgerCode = "ORIGINAL"
        };
        db.Add(existing);
        await db.SaveChangesAsync();
        using var data = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
            "code,name,hsnCode,defaultSurchargeRate,defaultTaxRatePercent,ledgerCode\n" +
            "imp-freight,New freight,,5,5,IGNORED\nimp-load,Loading,,1.5000,5,IGNORED\nimp-bad,Invalid,,1.00001,5,IGNORED"));
        var preview = JsonSerializer.SerializeToElement(await commands.Handle(
            new PreviewImportCommand("charge-types", new("charge-types.csv", data.Length, data)), default));
        Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(2));
        Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(1));
        var batchId = preview.GetProperty("BatchId").GetGuid();
        var command = new ConfirmImportCommand(batchId, new("skip"));
        var confirmed = JsonSerializer.SerializeToElement(await commands.Handle(command, default));
        var replay = JsonSerializer.SerializeToElement(await commands.Handle(command, default));
        Assert.That(confirmed.GetProperty("created").GetInt32(), Is.EqualTo(1));
        Assert.That(replay.GetProperty("skipped").GetInt32(), Is.EqualTo(1));
        var created = await db.Set<M03ChargeType>().SingleAsync(row => row.Code == "IMP-LOAD");
        Assert.That(created.DefaultSurchargeRate, Is.EqualTo(1.5m));
        Assert.That(created.LedgerCode, Is.Null);
        Assert.That(existing.LedgerCode, Is.EqualTo("ORIGINAL"));
        await commands.Handle(new UndoImportCommand(batchId), default);
        Assert.That(created.IsActive, Is.False);
        Assert.That(existing.IsActive, Is.True);
    }

    [Test]
    public async Task ConsolidatedWorkbookStagesDependenciesWithoutPersistingAndConfirmsOnce()
    {
        await using var db = Open(first);
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var access = new MasterFixtureAccess(db, first, actor);
        var commands = new FleetCommercialImportCommandHandlers(access,
            new EfMastersWriteStore(db, access, null!, null!, new EphemeralDataProtectionProvider(),
                new OnboardingStore(db, first)));
        var file = new FleetCommercialQueryHandlers(null!, null!).GetInitialSetupWorkbook();
        using var workbook = new MemoryStream();
        await workbook.WriteAsync(file.Content);
        workbook.Position = 0;
        using (var archive = new ZipArchive(workbook, ZipArchiveMode.Update, true))
        {
            void AddRow(string type, int index, params string[] values)
            {
                var path = $"xl/worksheets/sheet{FleetCommercialQueryHandlers.InitialSetupSheetOrder.ToList().IndexOf(type) + 1}.xml";
                var entry = archive.GetEntry(path)!;
                XDocument sheet;
                using (var input = entry.Open()) sheet = XDocument.Load(input);
                var ns = sheet.Root!.Name.Namespace;
                sheet.Descendants(ns + "sheetData").Single().Add(new XElement(ns + "row",
                    new XAttribute("r", index), values.Select((value, column) =>
                        new XElement(ns + "c", new XAttribute("r", $"{(char)('A' + column)}{index}"),
                            new XAttribute("t", "inlineStr"), new XElement(ns + "is", new XElement(ns + "t", value))))));
                entry.Delete();
                using var output = archive.CreateEntry(path).Open();
                sheet.Save(output);
            }

            AddRow("units", 2, "SETBOX", "Setup Box", "box");
            AddRow("units", 3, "SETCASE", "Setup Case", "case");
            AddRow("unit-conversions", 2, "SETCASE", "SETBOX", "12");
            AddRow("payment-terms", 2, "Consolidated fixture term", "15");
        }
        workbook.Position = 0;
        var preview = JsonSerializer.SerializeToElement(await commands.Handle(
            new PreviewImportCommand("initial-setup", new(file.FileName, workbook.Length, workbook)), default));
        Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(4));
        Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.Zero);
        Assert.That(await db.Set<M03Unit>().AnyAsync(unit => unit.UnitCode == "SETCASE"), Is.False);
        var confirm = new ConfirmImportCommand(preview.GetProperty("BatchId").GetGuid(), new("skip"));
        var applied = JsonSerializer.SerializeToElement(await commands.Handle(confirm, default));
        var replay = JsonSerializer.SerializeToElement(await commands.Handle(confirm, default));
        Assert.That(applied.GetProperty("created").GetInt32(), Is.EqualTo(4));
        Assert.That(replay.GetProperty("created").GetInt32(), Is.EqualTo(4));
        Assert.That(await db.Set<M03UnitConversion>().CountAsync(conversion =>
            conversion.FromUnitCode == "SETCASE" && conversion.ToUnitCode == "SETBOX"), Is.EqualTo(1));
        Assert.That(await db.Set<M03PaymentTerm>().AnyAsync(term =>
            term.Name == "Consolidated fixture term" && term.DueDays == 15), Is.True);
    }

    [Test]
    public async Task PartyImportRejectsConflictingIdentifiersAtPreviewAndConfirmation()
    {
        await using var db = Open(first);
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var access = new MasterFixtureAccess(db, first, actor);
        var commands = new FleetCommercialImportCommandHandlers(access,
            new EfMastersWriteStore(db, access, null!, null!, new EphemeralDataProtectionProvider(),
                new OnboardingStore(db, first)));
        var panMatch = new M03Party
        {
            TenantId = first.TenantId, PartyId = Guid.NewGuid(), LegalName = "PAN Fixture", Pan = "AAACP1234A"
        };
        db.Add(panMatch);
        await db.SaveChangesAsync();

        async Task<JsonElement> Preview()
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                "legalName,pan,city\nCity Fixture,AAACP1234A,Pune"));
            return JsonSerializer.SerializeToElement(await commands.Handle(
                new PreviewImportCommand("suppliers", new("suppliers.csv", stream.Length, stream)), default));
        }

        var initialPreview = await Preview();
        Assert.That(initialPreview.GetProperty("validRows").GetInt32(), Is.EqualTo(1));

        db.Add(new M03Party
        {
            TenantId = first.TenantId, PartyId = Guid.NewGuid(), LegalName = "City Fixture", City = "Pune"
        });
        await db.SaveChangesAsync();

        var confirm = new ConfirmImportCommand(initialPreview.GetProperty("BatchId").GetGuid(), new("update"));
        await Assert.ThrowsAsync<ValidationException>(() => commands.Handle(confirm, default));
        var currentPreview = await Preview();
        Assert.That(currentPreview.GetProperty("validRows").GetInt32(), Is.Zero);
        Assert.That(currentPreview.GetProperty("errorRows")[0].GetProperty("Message").GetString(),
            Does.Contain("matches more than one"));
        await db.Entry(panMatch).ReloadAsync();
        Assert.That(panMatch.LegalName, Is.EqualTo("PAN Fixture"));
    }

    [Test]
    public async Task LinkedMasterImportsResolveBusinessNamesAndPreserveConsentAndHistory()
    {
        await using var db = Open(first);
        var actor = new M02User { TenantId = first.TenantId, UserId = Guid.NewGuid() };
        var access = new MasterFixtureAccess(db, first, actor);
        var commands = new FleetCommercialImportCommandHandlers(access,
            new EfMastersWriteStore(db, access, null!, null!, new EphemeralDataProtectionProvider(),
                new OnboardingStore(db, first)));
        var customer = Guid.NewGuid();
        var supplier = Guid.NewGuid();
        var site = Guid.NewGuid();
        db.AddRange(
            new M03Party { TenantId = first.TenantId, PartyId = customer, LegalName = "Linked Import Buyer" },
            new M03Party { TenantId = first.TenantId, PartyId = supplier, LegalName = "Linked Import Supplier" },
            new M03Party { TenantId = first.TenantId, PartyId = Guid.NewGuid(), LegalName = "Ambiguous Import Party" },
            new M03Party { TenantId = first.TenantId, PartyId = Guid.NewGuid(), LegalName = "Ambiguous Import Party" },
            new M03PartyRole { TenantId = first.TenantId, PartyId = supplier, RoleCode = "Supplier" },
            new M03Site { TenantId = first.TenantId, SiteId = site, CustomerPartyId = customer, Name = "Linked Import Site" });
        await db.SaveChangesAsync();

        async Task<Guid> Confirm(string type, string csv)
        {
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(csv));
            var source = new ImportUploadFile(type + ".csv", stream.Length, stream);
            var preview = JsonSerializer.SerializeToElement(await commands.Handle(new PreviewImportCommand(type, source), default));
            Assert.That(preview.GetProperty("validRows").GetInt32(), Is.EqualTo(1));
            Assert.That(preview.GetProperty("errorRows").GetArrayLength(), Is.EqualTo(1));
            var id = preview.GetProperty("BatchId").GetGuid();
            var command = new ConfirmImportCommand(id, new("skip"));
            var confirmed = JsonSerializer.SerializeToElement(await commands.Handle(command, default));
            var replay = JsonSerializer.SerializeToElement(await commands.Handle(command, default));
            Assert.That(confirmed.GetProperty("created").GetInt32(), Is.EqualTo(1));
            Assert.That(replay.GetProperty("created").GetInt32(), Is.EqualTo(1));
            return id;
        }

        var contacts = await Confirm("contacts", "party,site,name,role,email,emailConsent\n" +
            "Linked Import Buyer,Linked Import Site,Fixture Coordinator,Coordinator,fixture@example.invalid,true\n" +
            "Ambiguous Import Party,,Other,Coordinator,other@example.invalid,true");
        var plants = await Confirm("plants", "supplier,branch,name,address,city,stateCode,capacityPerHour,grades\n" +
            "Linked Import Supplier,Site,Fixture Plant,Test Road,Pune,27,15.125,M25; M30\n" +
            "Linked Import Buyer,Site,Wrong Role,Test Road,Pune,27,5,M25");
        var contact = await db.Set<M03Contact>().SingleAsync(item => item.PartyId == customer);
        var plant = await db.Set<M03Plant>().SingleAsync(item => item.SupplierPartyId == supplier);
        Assert.That(contact.SiteId, Is.EqualTo(site));
        Assert.That(contact.EmailConsent || contact.SmsConsent || contact.WhatsAppConsent, Is.False);
        Assert.That(plant.BranchId, Is.EqualTo(branch));
        Assert.That(plant.CapacityPerHour, Is.EqualTo(15.125m));
        Assert.That(await db.Set<M02AuditEvent>().CountAsync(row => row.Action == "ImportCreate" &&
            (row.EntityId == contact.ContactId || row.EntityId == plant.PlantId)), Is.EqualTo(2));
        await commands.Handle(new UndoImportCommand(contacts), default);
        await commands.Handle(new UndoImportCommand(plants), default);
        Assert.That(contact.IsActive || plant.IsActive, Is.False);
    }

    [Test] public async Task ProvisionReservesFirstSeatAndSuspensionStopsChanges(){
        var scope=new Scope(Guid.NewGuid());
        await using var db=Open(scope);
        var store=new OnboardingStore(db,scope);
        var limits=new Limits(2,50000,100,2);
        await store.Create(new(scope.TenantId,"Pilot","Selected","first@example.invalid",["P1-M01"],limits),"platform",new Setup());
        var t=await store.Current();
        Assert.That(OnboardingStore.Decode(t).Invitations.Single().Role,Is.EqualTo("TenantAdmin"));
        var queued=await db.Database.SqlQuery<long>($"SELECT count(*) AS \"Value\" FROM onboarding_invitation WHERE tenant_id={scope.TenantId}").SingleAsync();
        Assert.That(queued,Is.EqualTo(1));
        await store.Mutate(1,"Suspend","platform",(tenant,_)=>SetupRules.Transition(tenant,"Suspended",DateTimeOffset.UtcNow),true);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(()=>store.Mutate(2,"Edit","admin",(tenant,setup)=>setup.SkipInvite=true));
        await store.Mutate(2,"Recover","platform",(tenant,_)=>SetupRules.Transition(tenant,"Active",DateTimeOffset.UtcNow),true);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>store.Mutate(1,"Stale","admin",(tenant,setup)=>setup.SkipInvite=true));
        Assert.That(await db.Set<SetupEvent>().CountAsync(),Is.EqualTo(3));
    }
    [Test]
    public async Task Sales_and_receipt_vouchers_share_the_displayed_series_and_retries_preserve_identity()
    {
        await using var db = Open(first);
        var engine = new M12PostingEngine(db);
        var actor = Guid.NewGuid();
        var date = new DateOnly(2026, 4, 1);
        Berynx.Application.Accounting.M12PostCommand Command(string type) => new(
            first.TenantId, actor, branch, date, type, "M11", Guid.NewGuid(), Guid.NewGuid().ToString(),
            "Series test", [new("bank", null, branch, null, null, null, "Debit", 1m, 0m),
                            new("receivables", null, branch, null, null, null, "Credit", 0m, 1m)], false);
        // A counter created by the older per-type allocator must keep its high-water mark.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO m12_voucher_number_counter ("TenantId","BranchId","VoucherType","CalendarYear","NextNumber")
            VALUES ({first.TenantId},{branch},'Sales',2026,7)
            """);
        var sales = await engine.PostAsync(Command("Sales"), default);
        var receipt = Command("Receipt");
        var posted = await engine.PostAsync(receipt, default);
        var replay = await engine.PostAsync(receipt, default);
        Assert.That(sales.Number, Is.EqualTo("SV-2026-000007"));
        Assert.That(posted.Number, Is.EqualTo("SV-2026-000008"));
        Assert.That(replay.VoucherId, Is.EqualTo(posted.VoucherId));
    }

    [Test]
    public async Task Filed_gst_period_protects_source_posting_and_allows_exact_replay_and_later_corrections()
    {
        await using var db = Open(first);
        var engine = new M12PostingEngine(db);
        var actor = Guid.NewGuid();
        var month = new DateOnly(2026, 2, 1);
        var later = month.AddMonths(1);
        M12PostCommand Command(string module, string type, DateOnly date) => new(
            first.TenantId, actor, branch, date, type, module, Guid.NewGuid(), Guid.NewGuid().ToString(),
            "Filing fixture", [new("bank", null, branch, null, null, null, "Debit", 10m, 0m),
                              new("receivables", null, branch, null, null, null, "Credit", 0m, 10m)], false);
        var invoice = Command("M10", "Sales", month);
        var purchase = Command("M07", "Purchase", month.AddDays(27));
        var postedInvoice = await engine.PostAsync(invoice, default);
        var postedPurchase = await engine.PostAsync(purchase, default);
        var writeStore = new EfGstWriteStore(db, new FilingAccess());
        var unmatched = await writeStore.MarkFiled(first.TenantId, actor, new(month, null), default);
        Assert.That(unmatched.Kind, Is.EqualTo(ApplicationResultKind.Conflict));
        var customer = new M03Party { TenantId = first.TenantId, PartyId = Guid.NewGuid(), LegalName = "GST fixture customer" };
        db.Add(customer);
        db.Add(new M10Invoice
        {
            TenantId = first.TenantId, BranchId = branch, CustomerPartyId = customer.PartyId,
            InvoiceId = invoice.SourceEntityId!.Value, Number = "GST-FIXTURE-01", IdempotencyKey = invoice.IdempotencyKey,
            InvoiceDate = month, Status = "Posted", PostedAt = DateTimeOffset.UtcNow, VoucherId = postedInvoice.VoucherId,
            TaxableAmount = 8m, CgstAmount = 1m, SgstAmount = 1m, TotalAmount = 10m,
            CustomerGstinSnapshot = "27AAPFU0939F1ZV", PlaceOfSupplyStateCode = "27"
        });
        await db.SaveChangesAsync();
        var filing = await writeStore.MarkFiled(first.TenantId, actor, new(month, null), default);
        Assert.That(filing.Kind, Is.EqualTo(ApplicationResultKind.Ok));

        var exactReplay = await engine.PostAsync(invoice, default);
        Assert.That(exactReplay.VoucherId, Is.EqualTo(postedInvoice.VoucherId));
        await Assert.ThrowsAsync<InvalidOperationException>(() => engine.PostAsync(invoice with { VoucherDate = later }, default));
        await Assert.ThrowsAsync<ValidationException>(() => engine.PostAsync(Command("M10", "Sales", month), default));
        await Assert.ThrowsAsync<ValidationException>(() => engine.PostAsync(Command("M07", "Purchase", month.AddDays(27)), default));
        await Assert.ThrowsAsync<ValidationException>(() => engine.PostAsync(Command("M11", "CreditNote", month), default));
        await Assert.ThrowsAsync<ValidationException>(() => engine.PostAsync(Command("M11", "DebitNote", month), default));

        var receipt = await engine.PostAsync(Command("M11", "Receipt", month), default);
        var creditCommand = Command("M11", "CreditNote", later);
        var credit = await engine.PostAsync(creditCommand, default);
        db.Add(new M11Note
        {
            TenantId = first.TenantId, BranchId = branch, CustomerPartyId = customer.PartyId,
            InvoiceId = invoice.SourceEntityId, NoteId = creditCommand.SourceEntityId!.Value, NoteType = "CreditNote",
            Number = "GST-CN-01", IdempotencyKey = creditCommand.IdempotencyKey, NoteDate = later, Status = "Posted",
            PostedAt = DateTimeOffset.UtcNow, VoucherId = credit.VoucherId, TaxableAmount = 8m,
            CgstAmount = 1m, SgstAmount = 1m, TotalAmount = 10m
        });
        await db.SaveChangesAsync();
        var readStore = new EfGstReadStore(db, new FilingAccess());
        var json = new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web);
        var originalMonth = System.Text.Json.JsonSerializer.SerializeToElement(await readStore.GetWorkspace(actor, month, default), json);
        var correctionMonth = System.Text.Json.JsonSerializer.SerializeToElement(await readStore.ExportGstr1(actor, later, default), json);
        Assert.That(originalMonth.GetProperty("outwardTax").GetProperty("total").GetDecimal(), Is.EqualTo(2m));
        Assert.That(correctionMonth.GetProperty("outwardTax").GetProperty("total").GetDecimal(), Is.EqualTo(-2m));
        Assert.That(correctionMonth.GetProperty("outwardMovements")[0].GetProperty("invoiceNumber").GetString(), Is.EqualTo("GST-FIXTURE-01"));
        Assert.That(receipt.VoucherId, Is.Not.EqualTo(credit.VoucherId));
        var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
            .Where(x => x.VoucherId == postedInvoice.VoucherId || x.VoucherId == postedPurchase.VoucherId).ToArrayAsync();
        var saleReversal = Command("M10", "Sales", later) with
        {
            SourceEntityId = invoice.SourceEntityId, ReversalOfVoucherId = postedInvoice.VoucherId,
            Lines = M12Rules.ReversalLines(originalLines.Where(x => x.VoucherId == postedInvoice.VoucherId)),
        };
        await Assert.ThrowsAsync<ValidationException>(() => engine.PostAsync(saleReversal, default));
        var purchaseReversal = Command("M07", "Purchase", later) with
        {
            SourceEntityId = purchase.SourceEntityId, ReversalOfVoucherId = postedPurchase.VoucherId,
            Lines = M12Rules.ReversalLines(originalLines.Where(x => x.VoucherId == postedPurchase.VoucherId)),
        };
        var reversal = await engine.PostAsync(purchaseReversal, default);
        Assert.That(await db.Set<M12Voucher>().AsNoTracking().AnyAsync(x => x.VoucherId == reversal.VoucherId &&
            x.VoucherDate == later && x.ReversalOfVoucherId == postedPurchase.VoucherId), Is.True);
    }

    [Test] public async Task ForeignTenantCannotReadOrWrite(){
        await using var db=Open(other);
        Assert.That(await db.Set<Tenant>().CountAsync(),Is.Zero);
        Assert.That(await db.Set<OpeningItem>().CountAsync(),Is.Zero);
        Assert.That(await db.Set<SetupEvent>().CountAsync(),Is.Zero);
        db.Add(new OpeningItem{TenantId=first.TenantId,Id=Guid.NewGuid(),Kind="Cash",Ledger="Till",Debit=1});
        await Assert.ThrowsAsync<UnauthorizedAccessException>(async()=>await db.SaveChangesAsync());
    }
    [Test] public async Task GoLiveLocksOpeningsAndPostingNumbersSurviveRollbackAndRetries()
    {
        await using var db=Open(first);var store=new OnboardingStore(db,first);
        OpeningItem Cash()=>new(){Kind="Cash",Ledger="Till",Debit=1};
        await store.SaveOpenings(0,[Cash()],"test");
        await Assert.ThrowsAsync<ValidationException>(()=>store.GoLive(1,"test"));
        await store.SaveOpenings(1,[Cash(),new(){Kind="Ledger",Ledger="Opening equity",Credit=1}],"test");
        await store.GoLive(2,"test");await store.GoLive(2,"test");
        await Assert.ThrowsAsync<ValidationException>(()=>store.SaveOpenings(3,[],"test"));
        async Task<string> Post(Guid id,bool commit,Guid? postingBranch=null){
            await using var context=Open(first);await using var tx=await context.Database.BeginTransactionAsync();
            var targetBranch=postingBranch??branch;
            var number=await new PostingNumbers(context,first,new BranchScope(targetBranch)).Assign(id,targetBranch,"Invoice",new(2026,4,1),default);
            if(commit)await tx.CommitAsync();else await tx.RollbackAsync();
            return number.Number;
        }
        var retry=Guid.NewGuid();var rolledBack=await Post(retry,false);
        Assert.That(await Post(retry,true),Is.EqualTo(rolledBack));
        var numbers=await Task.WhenAll(Post(retry,true),Post(Guid.NewGuid(),true),Post(Guid.NewGuid(),true));
        Assert.That(numbers.Order(),Is.EqualTo(new[]{"A2627/0001","A2627/0002","A2627/0003"}));
        Assert.That(await Post(Guid.NewGuid(),true,otherBranch),Is.EqualTo("B2627/0001"));
    }
}
