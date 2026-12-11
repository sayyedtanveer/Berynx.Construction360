using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Berynx.Api.IdentityAccess;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;

namespace Berynx.IntegrationTests;

[NonParallelizable]
public sealed class SupplierSettlementPersistenceTests
{
    private sealed record Scope(Guid TenantId) : ICurrentTenantContext;
    private readonly string schema = "m07_payment_test_" + Guid.NewGuid().ToString("N");
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid branch = Guid.NewGuid();
    private readonly Guid otherBranch = Guid.NewGuid();
    private readonly Guid supplier = Guid.NewGuid();
    private readonly Guid product = Guid.NewGuid();
    private readonly Guid actor = Guid.NewGuid();
    private readonly Guid controller = Guid.NewGuid();
    private readonly DateOnly paymentDate = new(2026, 12, 8);
    private readonly string fixturePassword = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private string? connection;
    private DbContextOptions<BerynxDbContext> options = null!;

    [OneTimeSetUp]
    public async Task Prepare()
    {
        var value = Environment.GetEnvironmentVariable("BERYNX_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(value)) Assert.Ignore("Set BERYNX_TEST_POSTGRES for the disposable settlement tests.");
        var builder = new NpgsqlConnectionStringBuilder(value);
        if (builder.Host is not ("localhost" or "127.0.0.1" or "::1") || builder.Database?.EndsWith("_test") != true)
            throw new InvalidOperationException("Supplier settlement tests require a local database ending in _test.");
        await using var setup = new NpgsqlConnection(value);
        await setup.OpenAsync();
        await using var create = new NpgsqlCommand("CREATE SCHEMA " + schema, setup);
        await create.ExecuteNonQueryAsync();
        connection = value;
        builder.SearchPath = schema;
        options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(builder.ConnectionString).Options;
        await using var db = Open();
        await db.Database.MigrateAsync();
    }

    [OneTimeTearDown]
    public async Task Cleanup()
    {
        if (connection is null) return;
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var drop = new NpgsqlCommand("DROP SCHEMA " + schema + " CASCADE", db);
        await drop.ExecuteNonQueryAsync();
    }

    [Test]
    public async Task PaymentAdvanceAndReversalReconcileBillsAndVouchersWithRealBranchGrants()
    {
        var bill = Guid.NewGuid();
        var laterBill = Guid.NewGuid();
        await Seed(bill, laterBill);
        using var environment = new TestEnvironment(new Dictionary<string, string?>
        {
            ["ConnectionStrings__DefaultConnection"] = options.Extensions.OfType<Microsoft.EntityFrameworkCore.Infrastructure.RelationalOptionsExtension>().Single().ConnectionString,
            ["Jwt__Issuer"] = "settlement-fixture",
            ["Jwt__Audience"] = "settlement-fixture",
            ["Jwt__SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(48))
        });
        using var applicationHost = new TestApplicationFactory();
        using var poster = await Login(applicationHost, "fixture-poster@example.invalid");
        using var reviewer = await Login(applicationHost, "fixture-controller@example.invalid");
        Assert.That(await AgedReviewCount(reviewer), Is.EqualTo(1));
        using var forbiddenStatement = await poster.GetAsync(StatementPath(otherBranch, paymentDate, paymentDate));
        Assert.That(forbiddenStatement.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        const string reference = "fixture-transfer-1001";
        var post = new SupplierPaymentWrite(Guid.NewGuid(), supplier, branch, paymentDate, "Bank", reference,
            1500m, 1470m, true, [new(bill, 1000m)]);
        var denied = await poster.PostAsJsonAsync("/api/v1/m07/supplier-payments", post with { BranchId = otherBranch });
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));

        var preview = await Run(x => x.PreviewPayment(actor, new(supplier, branch, paymentDate, 1500m), default));
        Assert.That(Value(preview).GetProperty("tdsAmount").GetDecimal(), Is.EqualTo(30m));
        Assert.That((await Run(x => x.PostPayment(actor, tenant, post with { ExpectedNetAmount = 1500m }, default))).Kind,
            Is.EqualTo(ApplicationResultKind.Conflict));
        var response = await poster.PostAsJsonAsync("/api/v1/m07/supplier-payments", post);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), () => response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var postedId = result.GetProperty("journalId").GetGuid();
        Assert.That(result.GetProperty("netBankAmount").GetDecimal(), Is.EqualTo(1470m));
        var paidStatement = await poster.GetFromJsonAsync<SupplierStatement>(StatementPath(branch, paymentDate, paymentDate));
        Assert.That(paidStatement!.Opening, Is.EqualTo(500m));
        Assert.That(paidStatement.Credit, Is.EqualTo(1000m));
        Assert.That(paidStatement.Debit, Is.EqualTo(1500m));
        Assert.That(paidStatement.Closing, Is.Zero);
        Assert.That(paidStatement.Ageing.Total, Is.EqualTo(500m));
        Assert.That(paidStatement.Entries.Select(x => x.Kind), Is.EquivalentTo(new[] { "Bill", "Payment" }));
        await using (var postedDb = Open())
        {
            var paidBill = await postedDb.Set<M07SupplierInvoice>().SingleAsync(x => x.SupplierInvoiceId == bill);
            Assert.That(paidBill.PaidAmount, Is.EqualTo(1000m));
            Assert.That(paidBill.Status, Is.EqualTo("Paid"));
        }
        Assert.That(Value(await Run(x => x.PostPayment(actor, tenant, post, default))).GetProperty("duplicate").GetBoolean(), Is.True);
        var duplicate = await Run(x => x.PostPayment(actor, tenant,
            post with { SubmissionId = Guid.NewGuid(), Reference = reference.ToUpperInvariant() }, default));
        Assert.That(duplicate.Kind, Is.EqualTo(ApplicationResultKind.Conflict));
        var worklist = await Run(x => x.List(actor, branch, supplier, 1, default));
        Assert.That(Value(worklist).GetProperty("rows")[0].GetProperty("unallocatedAdvance").GetDecimal(), Is.EqualTo(500m));
        var outside = await Run(x => x.List(actor, otherBranch, null, 1, default));
        Assert.That(Value(outside).GetProperty("total").GetInt32(), Is.Zero);

        var application = new SupplierAdvanceApply(Guid.NewGuid(), result.GetProperty("version").GetInt64(),
            laterBill, 350m, paymentDate.AddDays(1));
        var applied = await Run(x => x.ApplyAdvance(actor, tenant, post.SubmissionId, application, default));
        Assert.That(applied.Kind, Is.EqualTo(ApplicationResultKind.Ok), () => JsonSerializer.Serialize(applied));
        Assert.That(Value(await Run(x => x.ApplyAdvance(actor, tenant, post.SubmissionId, application, default)))
            .GetProperty("duplicate").GetBoolean(), Is.True);
        var second = await Run(x => x.ApplyAdvance(actor, tenant, post.SubmissionId,
            application with { SubmissionId = Guid.NewGuid(), Version = Value(applied).GetProperty("version").GetInt64(), Amount = 150m }, default));
        Assert.That(second.Kind, Is.EqualTo(ApplicationResultKind.Ok), () => JsonSerializer.Serialize(second));
        await using (var appliedDb = Open())
        {
            var advancedBill = await appliedDb.Set<M07SupplierInvoice>().SingleAsync(x => x.SupplierInvoiceId == laterBill);
            Assert.That(advancedBill.PaidAmount, Is.EqualTo(500m));
            Assert.That(advancedBill.Status, Is.EqualTo("Paid"));
        }
        Assert.That(await AgedReviewCount(reviewer), Is.Zero);
        var reversal = new SupplierPaymentReverse(Value(second).GetProperty("version").GetInt64(), paymentDate.AddDays(2), "Fixture bank reversal");
        Assert.That((await Run(x => x.ReversePayment(actor, tenant, post.SubmissionId, reversal, default))).Kind,
            Is.EqualTo(ApplicationResultKind.NotFound));
        await using (var lockDb = Open())
        {
            var period = new M12FinancialPeriod { TenantId = tenant, PeriodStart = new(2026, 12, 1), PeriodEnd = new(2026, 12, 31),
                IsLocked = true, LockReason = "Fixture closed period" };
            lockDb.Add(period);
            await lockDb.SaveChangesAsync();
            Assert.That((await Run(x => x.ReversePayment(controller, tenant, post.SubmissionId, reversal, default))).Kind,
                Is.EqualTo(ApplicationResultKind.Conflict));
            period.IsLocked = false;
            await lockDb.SaveChangesAsync();
        }
        var reverseResponse = await reviewer.PostAsJsonAsync($"/api/v1/m07/supplier-payments/{post.SubmissionId}/reverse", reversal);
        Assert.That(reverseResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK), () => reverseResponse.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        var reversed = await reverseResponse.Content.ReadFromJsonAsync<JsonElement>();
        var reversedId = reversed.GetProperty("reversalJournalId").GetGuid();
        var reversalDate = paymentDate.AddDays(2);
        var reversalPath = StatementPath(branch, reversalDate, reversalDate);
        var reversalStatement = await reviewer.GetFromJsonAsync<SupplierStatement>(reversalPath);
        Assert.That(reversalStatement!.Opening, Is.Zero);
        Assert.That(reversalStatement.Closing, Is.EqualTo(1500m));
        Assert.That(reversalStatement.Ageing.Total, Is.EqualTo(1500m));
        Assert.That(reversalStatement.Entries.Single().VoucherId, Is.EqualTo(reversedId));
        var csv = await reviewer.GetStringAsync(reversalPath.Replace("?", "/export.csv?", StringComparison.Ordinal));
        Assert.That(csv, Does.Contain("Closing balance,1500.00").And.Contain("Payment reversal"));
        Assert.That(await AgedReviewCount(reviewer), Is.EqualTo(1));
        Assert.That(Value(await Run(x => x.ReversePayment(controller, tenant, post.SubmissionId, reversal, default)))
            .GetProperty("duplicate").GetBoolean(), Is.True);

        await using var db = Open();
        var balances = await db.Set<M07SupplierInvoice>().ToArrayAsync();
        Assert.That(balances.Select(x => x.PaidAmount), Is.All.EqualTo(0m));
        Assert.That(balances.Select(x => x.Status), Is.All.EqualTo("Posted"));
        var paymentLines = await db.Set<M12VoucherLine>().Where(x => x.VoucherId == postedId || x.VoucherId == reversedId).ToArrayAsync();
        Assert.That(paymentLines.Where(x => x.VoucherId == postedId).Sum(x => x.Debit), Is.EqualTo(1500m));
        Assert.That(paymentLines.Single(x => x.VoucherId == postedId && x.LedgerCode == "fixture-withholding").Credit, Is.EqualTo(30m));
        Assert.That(paymentLines.GroupBy(x => x.LedgerCode).Select(x => x.Sum(line => line.Debit - line.Credit)), Is.All.EqualTo(0m));
        Assert.That(await db.Set<M07SupplierPaymentAllocation>().CountAsync(), Is.EqualTo(3));
    }

    private string StatementPath(Guid branchId, DateOnly from, DateOnly to) =>
        $"/api/v1/m07/supplier-statements?branchId={branchId:D}&supplierId={supplier:D}&from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

    private BerynxDbContext Open() => new(options, new Scope(tenant));
    private async Task<ApplicationResult> Run(Func<IM07SupplierPayments, Task<ApplicationResult>> action)
    {
        await using var db = Open();
        var access = new M02AccessService(db, new Scope(tenant), new HttpContextAccessor());
        return await action(new EfProcurementWriteStore(db, access, null!, new M12PostingEngine(db)));
    }

    private static JsonElement Value(ApplicationResult result) => JsonSerializer.SerializeToElement(result.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static async Task<int> AgedReviewCount(HttpClient reviewer)
    {
        var workspace = await reviewer.GetFromJsonAsync<JsonElement>("/api/v1/m13/workspace?periodStart=2026-12-01");
        return workspace.GetProperty("itc").GetProperty("agedUnpaidReview").GetProperty("total").GetInt32();
    }

    private async Task<HttpClient> Login(TestApplicationFactory factory, string email)
    {
        var client = factory.CreateClient();
        try
        {
            var response = await client.PostAsJsonAsync("/api/v1/m02/auth/login", new { email, password = fixturePassword });
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            var token = result.GetProperty("accessToken").GetString() ?? throw new InvalidOperationException("Fixture login did not return an access token.");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }
        catch { client.Dispose(); throw; }
    }

    private async Task Seed(Guid bill, Guid laterBill)
    {
        await using var db = Open();
        db.Add(new Tenant { TenantId = tenant, Name = "Supplier settlement fixture", Plan = "Test", Configuration = OnboardingStore.Encode(new Setup
        {
            Branches = [new(branch, "Fixture branch", "Test", ""), new(otherBranch, "Other branch", "Test", "")],
            Modules = ["M07", "M12", "M13"],
            Ledgers = [new("fixture-payables", "Fixture payables", "Liabilities"), new("fixture-bank", "Fixture bank", "Assets"),
                new("fixture-withholding", "Fixture withholding", "Liabilities"), new("fixture-purchase", "Fixture purchases", "Expenses"),
                new("fixture-input-tax", "Fixture input tax", "Assets")],
            M07SupplierWithholdingRules = [new("FIXTURE-ONLY", paymentDate, null, "GrossAbovePaymentThreshold", 1000m, 2m, "SYNTHETIC-TEST-ONLY")]
        }) });
        db.Add(new M03Party { TenantId = tenant, PartyId = supplier, LegalName = "Fixture Materials", TdsCategory = "FIXTURE-ONLY", IsActive = true });
        db.Add(new M03PartyRole { TenantId = tenant, PartyId = supplier, RoleCode = "Supplier" });
        db.Add(new M03Unit { TenantId = tenant, UnitCode = "EA", Name = "Each", Symbol = "ea" });
        db.Add(new M03Product { TenantId = tenant, ProductId = product, Code = "QA-MATERIAL", Name = "Fixture product", BaseUnitCode = "EA" });
        foreach (var (mapping, ledger) in new[] { (M12MappingCodes.Payables, "fixture-payables"),
            (M12MappingCodes.ReceiptBank, "fixture-bank"), (M12MappingCodes.TdsPayable, "fixture-withholding") })
            db.Add(new M12LedgerMapping { TenantId = tenant, MappingId = Guid.NewGuid(), BranchId = branch, MappingCode = mapping,
                LedgerCode = ledger, Gstin = "", EffectiveFrom = paymentDate, CreatedByUserId = actor, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        await SeedRole(db, actor, "fixture-poster", [IM07SupplierPayments.ViewPermission, IM07SupplierPayments.PostPermission,
            "global.view_cost", "m07.purchase_orders.view"]);
        await SeedRole(db, controller, "fixture-controller", [IM07SupplierPayments.ViewPermission, IM07SupplierPayments.ReversePermission,
            "global.view_cost", "m07.purchase_orders.view", "m13.gst.view"]);
        await SeedBill(db, bill, 1000m, paymentDate);
        await SeedBill(db, laterBill, 500m, paymentDate.AddDays(-190), 50m);
    }

    private async Task SeedRole(BerynxDbContext db, Guid userId, string key, string[] permissions)
    {
        var role = Guid.NewGuid();
        var email = $"{key}@example.invalid";
        var identity = new M02IdentityUser { Id = Guid.NewGuid(), Email = email, UserName = email, EmailConfirmed = true,
            NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString("N") };
        identity.PasswordHash = new PasswordHasher<M02IdentityUser>().HashPassword(identity, fixturePassword);
        db.Add(identity);
        db.Add(new M02User { TenantId = tenant, UserId = userId, IdentityUserId = identity.Id, ProviderSubject = identity.Id.ToString("D"),
            DisplayName = key, Email = email, Status = "Active" });
        db.Add(new M02Role { TenantId = tenant, RoleId = role, RoleKey = key, Name = key });
        foreach (var permission in permissions)
        {
            if (!await db.Set<M02PermissionCatalog>().AnyAsync(x => x.PermissionCode == permission))
            {
                var parts = permission.Split('.', 2);
                db.Add(new M02PermissionCatalog { PermissionCode = permission, Module = parts[0], Action = parts[1], Description = permission });
            }
            db.Add(new M02RolePermission { TenantId = tenant, RoleId = role, PermissionCode = permission });
        }
        db.Add(new M02UserRole { TenantId = tenant, AssignmentId = Guid.NewGuid(), UserId = userId, RoleId = role,
            ScopeType = "Branch", ScopeId = branch, AssignedAt = DateTimeOffset.UtcNow, AssignedBy = "settlement-test" });
        await db.SaveChangesAsync();
    }

    private async Task SeedBill(BerynxDbContext db, Guid id, decimal total, DateOnly date, decimal tax = 0)
    {
        var po = Guid.NewGuid();
        db.Add(new M07PurchaseOrder { TenantId = tenant, PurchaseOrderId = po, Number = $"PO-{po:N}", OrderDate = date,
            BranchId = branch, SupplierPartyId = supplier, SupplierNameSnapshot = "Fixture Materials", CreatedByUserId = actor,
            Status = "Received", IdempotencyKey = $"seed:{po:N}" });
        await db.SaveChangesAsync();
        var lines = new List<M12LineDraft> { new("fixture-purchase", null, branch, null, null, null, "Fixture bill", total - tax, 0),
            new("fixture-payables", supplier, branch, null, null, null, "Fixture bill", 0, total) };
        if (tax > 0) lines.Add(new("fixture-input-tax", null, branch, null, null, null, "Fixture purchase tax", tax, 0));
        var posted = await new M12PostingEngine(db).PostAsync(new(tenant, actor, branch, date, "Purchase", "M07", id,
            $"fixture:{id:N}", "Fixture bill", lines, false), default);
        db.Add(new M07SupplierInvoice { TenantId = tenant, SupplierInvoiceId = id, SupplierPartyId = supplier, PurchaseOrderId = po,
            Number = posted.Number, SupplierInvoiceNumber = $"BILL-{id:N}", InvoiceDate = date, DueDate = date.AddDays(10),
            Total = total, Subtotal = total - tax, TaxTotal = tax, Status = "Posted", PostedAt = DateTimeOffset.UtcNow,
            JournalId = posted.VoucherId, SubmissionFingerprint = "SYNTHETIC-MATCHED-BILL" });
        if (tax > 0)
        {
            var poLine = Guid.NewGuid();
            var receipt = Guid.NewGuid();
            var receiptLine = Guid.NewGuid();
            db.Add(new M07PurchaseOrderLine { TenantId = tenant, PurchaseOrderLineId = poLine, PurchaseOrderId = po, ProductId = product,
                ProductCodeSnapshot = "QA-MATERIAL", ProductNameSnapshot = "Fixture product", UnitCode = "EA", OrderedQuantity = 1, ReceivedQuantity = 1 });
            db.Add(new M07GoodsReceipt { TenantId = tenant, GoodsReceiptId = receipt, PurchaseOrderId = po, SupplierPartyId = supplier,
                Number = $"GRN-{receipt:N}", BranchId = branch, ReceiptDate = date, ReceivedByUserId = actor,
                Status = "Posted", IdempotencyKey = $"seed:{receipt:N}", PostedAt = DateTimeOffset.UtcNow });
            db.Add(new M07GoodsReceiptLine { TenantId = tenant, GoodsReceiptLineId = receiptLine, GoodsReceiptId = receipt,
                PurchaseOrderLineId = poLine, ReceivedQuantity = 1 });
            db.Add(new M07SupplierInvoiceLine { TenantId = tenant, InvoiceLineId = Guid.NewGuid(), SupplierInvoiceId = id, ProductId = product,
                GoodsReceiptLineId = receiptLine, PurchaseOrderLineId = poLine, Quantity = 1, TaxableAmount = total - tax, TaxAmount = tax, ItcEligible = true });
        }
        await db.SaveChangesAsync();
    }
}
