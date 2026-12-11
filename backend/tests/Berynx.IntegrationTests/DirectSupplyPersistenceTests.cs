using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Delivery;
using Berynx.Application.Documents;
using Berynx.Application.Invoicing;
using Berynx.Application.Procurement;
using Berynx.Application.Receivables;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using NUnit.Framework;

namespace Berynx.IntegrationTests;

[NonParallelizable]
public sealed class DirectSupplyPersistenceTests
{
    private sealed record Scope(Guid TenantId) : ICurrentTenantContext;

    private sealed class FixtureScanner : IM18MalwareScanner
    {
        public Task<M18ScanVerdict> ScanAsync(Stream content, CancellationToken ct) => Task.FromResult(M18ScanVerdict.Clean);
    }

    private const string Purchase = "/api/v1/m07/purchase-orders";
    private const string Gstin = "27ZZZZZ0000Z1ZQ";
    private const string SupplierGstin = "27ZZZZZ0001Z1ZP";
    private const string SupplierCategory = "SYNTHETIC-DIRECT-SUPPLY";
    private readonly Guid tenant = Guid.NewGuid();
    private readonly Guid branch = Guid.NewGuid();
    private readonly Guid otherBranch = Guid.NewGuid();
    private readonly Guid customer = Guid.NewGuid();
    private readonly Guid supplier = Guid.NewGuid();
    private readonly Guid plant = Guid.NewGuid();
    private readonly Guid site = Guid.NewGuid();
    private readonly Guid product = Guid.NewGuid();
    private readonly Guid salesOrder = Guid.NewGuid();
    private readonly Guid salesLine = Guid.NewGuid();
    private readonly Guid purchaseOrder = Guid.NewGuid();
    private readonly Guid purchaseLine = Guid.NewGuid();
    private readonly Guid pour = Guid.NewGuid();
    private readonly Guid competingPour = Guid.NewGuid();
    private readonly Guid operatorId = Guid.NewGuid();
    private readonly Guid supervisorId = Guid.NewGuid();
    private readonly Guid ownerId = Guid.NewGuid();
    private readonly string schema = "direct_supply_" + Guid.NewGuid().ToString("N");
    private readonly string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private readonly DateTimeOffset startedAt = DateTimeOffset.UtcNow.AddMinutes(-10);
    private DateOnly BusinessDate => DateOnly.FromDateTime(startedAt.ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    [Test]
    public async Task DirectSupplySettlesSupplierAndBillsOnlyIndependentlyVerifiedBuyerQuantity()
    {
        var rehearsal = Environment.GetEnvironmentVariable("BERYNX_DIRECT_SUPPLY_UAT");
        var connectionString = rehearsal ?? Environment.GetEnvironmentVariable("BERYNX_TEST_POSTGRES");
        if (string.IsNullOrWhiteSpace(connectionString)) Assert.Ignore("Configure a disposable localhost PostgreSQL test database.");
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        if (connection.Host is not ("localhost" or "127.0.0.1" or "::1") ||
            connection.Database?.EndsWith("_test", StringComparison.Ordinal) != true ||
            rehearsal is not null && connection.Database != "berynx_phase1_uat_test")
            throw new InvalidOperationException("Direct supply requires an isolated local test database.");

        await using var admin = new NpgsqlConnection(connection.ConnectionString);
        await admin.OpenAsync();
        if (rehearsal is null)
        {
            await using var create = new NpgsqlCommand($"CREATE SCHEMA {schema}", admin);
            await create.ExecuteNonQueryAsync();
        }
        connection.SearchPath = rehearsal is null ? schema : "public";
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(connection.ConnectionString).Options;
        var evidenceDirectory = Path.Combine(AppContext.BaseDirectory, "direct-supply-fixtures", schema);
        try
        {
            await using var db = new BerynxDbContext(options, new Scope(tenant));
            if (rehearsal is null) await db.Database.MigrateAsync();
            await Seed(db);
            using var env = new TestEnvironment(new Dictionary<string, string?>
            {
                ["ConnectionStrings__DefaultConnection"] = connection.ConnectionString,
                ["Jwt__Issuer"] = "direct-supply-fixture",
                ["Jwt__Audience"] = "direct-supply-fixture",
                ["Jwt__SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(48)),
                ["M18__Storage__RootPath"] = Path.Combine(evidenceDirectory, "documents"),
                ["DataProtection__KeyDirectory"] = Path.Combine(evidenceDirectory, "keys"),
                ["Logging__LogLevel__Default"] = "Warning",
                ["Phase1__OrderOverview__TenantIds__0"] = tenant.ToString("D"),
                ["Phase1__OrderOverview__DeliveryReconciliationTenantIds__0"] = tenant.ToString("D")
            });
            using var application = new TestApplicationFactory();
            using var factory = application.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
            {
                services.RemoveAll<IM18MalwareScanner>();
                services.AddSingleton<IM18MalwareScanner, FixtureScanner>();
            }));
            using var editor = await Login(factory, operatorId);
            using var outside = await Login(factory, otherBranch);
            using var supervisor = await Login(factory, supervisorId);
            using var owner = await Login(factory, ownerId);
            var po = $"{Purchase}/{purchaseOrder}";
            var dispatch = $"/api/v1/m08/pours/{pour}";
            var candidates = $"{dispatch}/supplier-commitments";
            var arrivals = $"{po}/direct-site-loads";

            Assert.That((await Get(editor, candidates)).GetProperty("rows").GetArrayLength(), Is.Zero);
            await Submit(editor, $"{po}/supplier-acknowledgement", new M07VersionWrite(1, null));
            Assert.That((await Get(editor, candidates)).GetProperty("rows").GetArrayLength(), Is.Zero);
            await Submit(editor, $"{po}/supplier-acknowledgement", new M07VersionWrite(2, "Synthetic supplier acknowledged fixture order."));
            Assert.That((await Get(editor, candidates)).GetProperty("rows")[0].GetProperty("availableQuantity").GetDecimal(), Is.EqualTo(10m));
            Assert.That((await outside.GetAsync(candidates)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            var transport = new SupplierTransportWrite(purchaseLine, "Synthetic carrier reference");
            var allocation = new M08TripPlanLine(null, null, 10m, null, null, transport);
            await Submit(editor, $"{dispatch}/trips", new M08TripPlanWrite(1, [allocation with { PlannedQuantity = 11m }]), HttpStatusCode.BadRequest);
            var plan = new M08TripPlanWrite(1, [allocation]);
            var attempts = await Task.WhenAll(editor.PostAsJsonAsync($"{dispatch}/trips", plan),
                editor.PostAsJsonAsync($"/api/v1/m08/pours/{competingPour}/trips", plan));
            using var first = attempts[0];
            using var second = attempts[1];
            Assert.That(attempts.Select(x => x.StatusCode), Is.EquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
            var planned = await attempts.Single(x => x.StatusCode == HttpStatusCode.Created).Content.ReadFromJsonAsync<JsonElement>();
            var trip = planned.GetProperty("trips")[0].GetProperty("tripId").GetGuid();
            var actions = $"/api/v1/m08/trips/{trip}/actions";
            Assert.That((await Get(editor, arrivals)).GetProperty("rows").GetArrayLength(), Is.Zero);
            var loaded = TripAction(1, "Loaded") with { LoadedQuantity = 10m, BatchSlipNumber = "QA-BATCH-001" };
            await Submit(editor, actions, loaded);
            Assert.That((await Submit(editor, actions, loaded)).GetProperty("duplicate").GetBoolean(), Is.True);
            await Submit(editor, actions, TripAction(2, "Dispatched"));
            await Submit(editor, actions, TripAction(3, "At site"));
            Assert.That((await Get(editor, arrivals)).GetProperty("rows")[0].GetProperty("tripId").GetGuid(), Is.EqualTo(trip));
            Assert.That((await outside.GetAsync(arrivals)).StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

            var receipt = new M07GoodsReceiptWrite(Guid.NewGuid().ToString("N"), BusinessDate, null, null, null,
                null, null, null, null, [new(purchaseLine, 10m, 0m, 0m, null, null, null, null)], new(trip, " QA-SUPPLY-01 "));
            var recorded = await Submit(editor, $"{po}/goods-receipts", receipt, HttpStatusCode.Created);
            var receiptId = recorded.GetProperty("goodsReceiptId").GetGuid();
            Assert.That((await Submit(editor, $"{po}/goods-receipts", receipt)).GetProperty("duplicate").GetBoolean(), Is.True);
            await Submit(editor, $"{po}/goods-receipts", receipt with { IdempotencyKey = Guid.NewGuid().ToString("N") }, HttpStatusCode.Conflict);
            await Submit(editor, $"/api/v1/m07/goods-receipts/{receiptId}/post", new M07VersionWrite(1, null));
            Assert.That((await Get(editor, arrivals)).GetProperty("rows").GetArrayLength(), Is.Zero);

            await Submit(editor, actions, TripAction(4, "Unloading"));
            var completed = await Submit(editor, actions, TripAction(5, "Completed") with
            {
                DeliveredQuantity = 8m, ReturnedQuantity = 2m, ExceptionReason = "Synthetic customer returned two units.", ReceiverName = "Fixture receiver"
            });
            Assert.That(completed.GetProperty("evidenceState").GetString(), Is.EqualTo("Missing"));
            var receiptLine = await db.Set<M07GoodsReceiptLine>().AsNoTracking().SingleAsync(x => x.GoodsReceiptId == receiptId);
            var bill = new M07SupplierInvoiceSubmission(Guid.NewGuid(), "QA-BILL-01", BusinessDate, BusinessDate.AddDays(7),
                "27", 1180m, null, [new(receiptLine.GoodsReceiptLineId, 10m, 100m, 90m, 90m, 0m, true)], true);
            await Submit(editor, $"{po}/supplier-invoices", bill);
            var tender = new SupplierPaymentWrite(Guid.NewGuid(), supplier, branch, BusinessDate, "Bank", "QA-BANK-001",
                1180m, 1180m, true, [new(bill.SubmissionId, 1180m)]);
            await Submit(editor, "/api/v1/m07/supplier-payments", tender);
            var eligible = await Get(editor, $"/api/v1/m10/eligible-challans?branchId={branch}");
            Assert.That(eligible.GetProperty("items").GetArrayLength(), Is.Zero);
            Assert.That(eligible.GetProperty("pendingVerification").GetInt32(), Is.EqualTo(1));
            var briefing = $"/api/v1/m15/briefing?branchId={branch}";
            Assert.That(await TileCount(owner, briefing, "Unverified deliveries"), Is.EqualTo(1));

            db.ChangeTracker.Clear();
            var grn = await db.Set<M07GoodsReceipt>().AsNoTracking().SingleAsync(x => x.GoodsReceiptId == receiptId);
            var buyer = await db.Set<M09DeliveryChallan>().AsNoTracking().SingleAsync(x => x.TripId == trip);
            var payable = await db.Set<M07SupplierInvoice>().AsNoTracking().SingleAsync(x => x.SupplierInvoiceId == bill.SubmissionId);
            var journey = await db.Set<M08Trip>().AsNoTracking().SingleAsync(x => x.TripId == trip);
            Assert.Multiple(() =>
            {
                Assert.That(grn.DirectSiteTripId, Is.EqualTo(trip));
                Assert.That(grn.SupplierDeliveryReference, Is.EqualTo("QA-SUPPLY-01"));
                Assert.That(receiptLine.ReceivedQuantity, Is.EqualTo(10m));
                Assert.That(buyer.DeliveredQuantity, Is.EqualTo(8m));
                Assert.That(buyer.ReturnedQuantity, Is.EqualTo(2m));
                Assert.That(buyer.Status, Is.EqualTo("Unverified"));
                Assert.That(payable.PaidAmount, Is.EqualTo(1180m));
                Assert.That(payable.Status, Is.EqualTo("Paid"));
                Assert.That(journey.PurchaseCostSnapshot, Is.EqualTo(1000m));
                Assert.That(journey.DriverId, Is.Null);
            });

            await Submit(editor, "/api/v1/m10/invoices/drafts",
                new M10CreateDraftRequest([buyer.ChallanId], BusinessDate, null, "buyer-before-review"), HttpStatusCode.Conflict);
            var deliveryApi = $"/api/v1/m08/trips/{trip}";
            await Submit(supervisor, $"{deliveryApi}/evidence-review", new M08EvidenceReviewWrite(journey.Version, "Verify",
                "Supplier acknowledgement alone is insufficient."), HttpStatusCode.Conflict);
            using var photo = new ByteArrayContent(Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aYHoAAAAASUVORK5CYII="));
            photo.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            using var assetResponse = await editor.PostAsync($"{deliveryApi}/evidence-assets?purpose=Photo&fileName=fixture.png", photo);
            var assetBody = await assetResponse.Content.ReadAsStringAsync();
            Assert.That(assetResponse.StatusCode, Is.EqualTo(HttpStatusCode.OK), assetBody);
            var asset = JsonSerializer.Deserialize<JsonElement>(assetBody);
            Assert.That(asset.GetProperty("scanStatus").GetString(), Is.EqualTo("Clean"));
            var uploaded = await db.Set<M08Trip>().AsNoTracking().SingleAsync(x => x.TripId == trip);
            var reviewSubmission = await Submit(editor, $"{deliveryApi}/evidence",
                new M08EvidenceResubmissionWrite(uploaded.Version, "Fixture receiver", null, null, asset.GetProperty("documentId").GetString(), "Synthetic buyer photo follows."));
            await Submit(supervisor, $"{deliveryApi}/evidence-review", new M08EvidenceReviewWrite(
                reviewSubmission.GetProperty("version").GetInt64(), "Verify", "Independent synthetic buyer proof reviewed."));
            eligible = await Get(editor, $"/api/v1/m10/eligible-challans?branchId={branch}");
            Assert.That(eligible.GetProperty("items")[0].GetProperty("deliveredQuantity").GetDecimal(), Is.EqualTo(8m));
            Assert.That(await TileCount(owner, briefing, "Unverified deliveries"), Is.Zero);
            Assert.That(await TileCount(owner, briefing, "Unbilled challans"), Is.EqualTo(1));
            var draft = await Submit(editor, "/api/v1/m10/invoices/drafts",
                new M10CreateDraftRequest([buyer.ChallanId], BusinessDate, "Synthetic buyer invoice", "buyer-after-review"), HttpStatusCode.Created);
            var invoice = draft.GetProperty("invoiceId").GetGuid();
            var invoiceDetails = await Get(editor, $"/api/v1/m10/invoices/{invoice}");
            await Submit(editor, $"/api/v1/m10/invoices/{invoice}/post",
                new M10InvoiceActionRequest(invoiceDetails.GetProperty("invoice").GetProperty("version").GetInt64(), "Post fixture buyer invoice."));
            var customerPayment = await Submit(editor, "/api/v1/m11/receipts/drafts", new M11ReceiptDraftRequest(
                customer, branch, BusinessDate, "Bank transfer", "QA-CUSTOMER-01", 1888m, 0m, 0m, null,
                "qa-customer-receipt", [new(invoice, 1888m)]), HttpStatusCode.Created);
            var customerReceipt = customerPayment.GetProperty("receiptId").GetGuid();
            var pendingReceipt = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == customerReceipt);
            await Submit(editor, $"/api/v1/m11/receipts/{customerReceipt}/post",
                new M11ReceiptPostRequest(pendingReceipt.Version, "Record synthetic customer transfer."));
            var customerLine = await db.Set<M10InvoiceLine>().AsNoTracking().SingleAsync(x => x.InvoiceId == invoice);
            var customerAllocation = await db.Set<M11ReceiptAllocation>().AsNoTracking().SingleAsync(x => x.ReceiptId == customerReceipt);
            var gst = await Get(editor, $"/api/v1/m13/workspace?periodStart={BusinessDate:yyyy-MM}-01");
            var overview = $"/api/v1/m06/orders/{salesOrder}/overview";
            var order360 = await Get(owner, overview);
            var delivery = order360.GetProperty("delivery");
            var costs = order360.GetProperty("costs");
            var scopedOverview = await Get(editor, overview);
            Assert.That(await TileCount(owner, briefing, "Unbilled challans"), Is.Zero);
            Assert.Multiple(() =>
            {
                Assert.That(customerLine.Quantity, Is.EqualTo(8m));
                Assert.That(customerLine.TaxableAmount, Is.EqualTo(1600m));
                Assert.That(customerAllocation.Amount, Is.EqualTo(1888m));
                Assert.That(gst.GetProperty("itc").GetProperty("eligible").GetDecimal(), Is.EqualTo(180m));
                Assert.That(gst.GetProperty("outwardTax").GetProperty("total").GetDecimal(), Is.EqualTo(288m));
                Assert.That(order360.GetProperty("quantities")[0].GetProperty("postedInvoiceQuantity").GetDecimal(), Is.EqualTo(8m));
                Assert.That(delivery.GetProperty("lines")[0].GetProperty("verifiedAccepted").GetDecimal(), Is.EqualTo(8m));
                Assert.That(delivery.GetProperty("lines")[0].GetProperty("returned").GetDecimal(), Is.EqualTo(2m));
                Assert.That(delivery.GetProperty("trips")[0].GetProperty("exceptionReason").GetString(), Does.Contain("returned two"));
                Assert.That(costs.GetProperty("postedMaterialCost").GetDecimal(), Is.EqualTo(1000m));
                Assert.That(costs.GetProperty("postedSalesLineRevenue").GetDecimal(), Is.EqualTo(1600m));
                Assert.That(scopedOverview.GetProperty("costs").ValueKind, Is.EqualTo(JsonValueKind.Null));
            });
            await VerifyCustomerAdvanceRefundReplay(editor, outside, db);
            await VerifyHistoricalReceivableAgeing(editor, outside, db);
        }
        finally
        {
            if (rehearsal is null)
            {
                await using var drop = new NpgsqlCommand($"DROP SCHEMA {schema} CASCADE", admin);
                await drop.ExecuteNonQueryAsync();
            }
            if (rehearsal is null && Directory.Exists(evidenceDirectory)) Directory.Delete(evidenceDirectory, recursive: true);
        }
    }

    private async Task VerifyCustomerAdvanceRefundReplay(HttpClient editor, HttpClient outside, BerynxDbContext db)
    {
        const string path = "/api/v1/m11/receipts";
        var draft = await Submit(editor, $"{path}/drafts", new M11ReceiptDraftRequest(
            customer, branch, BusinessDate, "Bank transfer", "QA-ADVANCE-01", 100m, 0m, 0m, null,
            "qa-customer-advance", []), HttpStatusCode.Created);
        var id = draft.GetProperty("receiptId").GetGuid();
        var created = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == id);
        await Submit(editor, $"{path}/{id}/post", new M11ReceiptPostRequest(created.Version, "Record synthetic advance."));
        var posted = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == id);

        var payout = new M11AdvanceRefundRequest(posted.Version, 30m, "Bank transfer",
            BusinessDate, "Refund part of the synthetic advance.", $"refund-test-{id:N}");
        var route = $"{path}/{id}/refund-advance";
        using var denied = await outside.PostAsJsonAsync(route, payout);
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        var original = await Submit(editor, route, payout);
        var staleReplay = await Submit(editor, route, payout);
        var amountAfterFirst = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == id);
        var currentReplay = await Submit(editor, route, payout with { Version = amountAfterFirst.Version });
        Assert.That(amountAfterFirst.AdvanceRefundedAmount, Is.EqualTo(30m));
        Assert.That(staleReplay.GetProperty("voucherId").GetGuid(), Is.EqualTo(original.GetProperty("voucherId").GetGuid()));
        Assert.That(currentReplay.GetProperty("idempotent").GetBoolean(), Is.True);

        using var differentIntent = await editor.PostAsJsonAsync(route,
            payout with { Version = amountAfterFirst.Version, Reason = "Another purpose." });
        Assert.That(differentIntent.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        using var unauthorizedReplay = await outside.PostAsJsonAsync(route, payout);
        Assert.That(unauthorizedReplay.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        using var tooPrecise = await editor.PostAsJsonAsync(route, payout with
        {
            Version = amountAfterFirst.Version, Amount = 0.001m, IdempotencyKey = $"refund-precision-{id:N}"
        });
        Assert.That(tooPrecise.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        using var cancellation = await editor.PostAsJsonAsync($"{path}/{id}/cancel",
            new M11ReceiptCancelRequest(amountAfterFirst.Version, "Refund already posted."));
        Assert.That(cancellation.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));

        var concurrentPayout = payout with
        {
            Version = amountAfterFirst.Version, Amount = 20m, IdempotencyKey = $"refund-concurrent-{id:N}"
        };
        var responses = await Task.WhenAll(editor.PostAsJsonAsync(route, concurrentPayout), editor.PostAsJsonAsync(route, concurrentPayout));
        using var first = responses[0];
        using var second = responses[1];
        Assert.That(responses.Select(x => x.StatusCode), Does.Contain(HttpStatusCode.OK));
        Assert.That(responses.Select(x => x.StatusCode), Is.SubsetOf(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict }));
        var replay = await Submit(editor, route, concurrentPayout);
        Assert.That(replay.GetProperty("idempotent").GetBoolean(), Is.True);
        var final = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == id);
        Assert.That(final.AdvanceRefundedAmount, Is.EqualTo(50m));
        Assert.That(await db.Set<M12Voucher>().CountAsync(x => x.SourceModule == "M11" && x.SourceEntityId == id &&
            x.VoucherType == "Payment"), Is.EqualTo(2));
        Assert.That(await db.Set<M11ReceivableEvent>().CountAsync(x => x.ReceiptId == id && x.EventType == "Advance refunded"), Is.EqualTo(2));
    }

    private async Task VerifyHistoricalReceivableAgeing(HttpClient editor, HttpClient outside, BerynxDbContext db)
    {
        var invoiceId = Guid.NewGuid();
        var snapshotDate = BusinessDate.AddDays(-1);
        const string number = "QA-HISTORICAL";
        var voucher = await new M12PostingEngine(db).PostAsync(new M12PostCommand(
            tenant, operatorId, branch, snapshotDate, "Sales", "M10", invoiceId, $"test-history-{invoiceId:N}",
            "Synthetic historical receivable", [
                new("receivables", customer, branch, site, null, null, "Fixture receivable", 100m, 0m),
                new("sales-revenue", null, branch, site, null, null, "Fixture revenue", 0m, 100m)
            ], false), CancellationToken.None);
        db.Add(new M10Invoice
        {
            TenantId = tenant, InvoiceId = invoiceId, BranchId = branch, CustomerPartyId = customer, SiteId = site,
            IdempotencyKey = $"test-history-{invoiceId:N}", Number = number, InvoiceDate = snapshotDate,
            DueDate = snapshotDate, TaxableAmount = 100m, TotalAmount = 100m, VoucherId = voucher.VoucherId,
            BranchGstinSnapshot = Gstin, CustomerNameSnapshot = "Synthetic builder", Status = "Posted",
            CreatedByUserId = operatorId, CreatedAt = startedAt, PostedAt = startedAt,
        });
        await db.SaveChangesAsync();

        string Ageing(DateOnly asOf) => $"/api/v1/m16/reports/R-A01?branchId={branch:D}&customerId={customer:D}&to={asOf:yyyy-MM-dd}";
        async Task<decimal> Outstanding(DateOnly asOf)
        {
            var result = await Get(editor, Ageing(asOf));
            var row = result.GetProperty("rows").EnumerateArray().Single(x => x.GetProperty("Invoice").GetString() == number);
            return row.GetProperty("Outstanding").GetDecimal();
        }

        Assert.That(await Outstanding(snapshotDate), Is.EqualTo(100m));
        using var denied = await outside.GetAsync(Ageing(snapshotDate));
        Assert.That(denied.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        const string receipts = "/api/v1/m11/receipts";
        var draft = await Submit(editor, $"{receipts}/drafts", new M11ReceiptDraftRequest(
            customer, branch, BusinessDate, "Bank transfer", "QA-HIST-COLLECTION", 40m, 0m, 0m, null,
            $"test-history-receipt-{invoiceId:N}", [new(invoiceId, 40m)]), HttpStatusCode.Created);
        var receiptId = draft.GetProperty("receiptId").GetGuid();
        var receipt = await db.Set<M11Receipt>().AsNoTracking().SingleAsync(x => x.ReceiptId == receiptId);
        await Submit(editor, $"{receipts}/{receiptId}/post",
            new M11ReceiptPostRequest(receipt.Version, "Record synthetic historical comparison."));

        Assert.That(await Outstanding(snapshotDate), Is.EqualTo(100m));
        Assert.That(await Outstanding(BusinessDate), Is.EqualTo(60m));
    }

    private M08TripActionWrite TripAction(long version, string action) =>
        new(Guid.NewGuid().ToString("N"), version, action, startedAt.AddSeconds(version),
            null, null, null, null, null, null, null, null, null, null);

    private async Task<HttpClient> Login(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory, Guid key)
    {
        var client = factory.CreateClient();
        try
        {
            var login = await Submit(client, "/api/v1/m02/auth/login", new { email = Email(key), password });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetProperty("accessToken").GetString());
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    private static string Email(Guid key) => $"direct-supply-{key:N}@example.invalid";

    private static async Task<JsonElement> Get(HttpClient client, string path) => (await client.GetFromJsonAsync<JsonElement>(path));

    private static async Task<int> TileCount(HttpClient client, string path, string title) =>
        (await Get(client, path)).GetProperty("tiles").EnumerateArray()
            .Single(x => x.GetProperty("title").GetString() == title).GetProperty("count").GetInt32();

    private static async Task<JsonElement> Submit(HttpClient client, string path, object value, HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var response = await client.PostAsJsonAsync(path, value);
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"{path}: {body}");
        return expected is HttpStatusCode.OK or HttpStatusCode.Created ? JsonSerializer.Deserialize<JsonElement>(body) : default;
    }

    private async Task Seed(BerynxDbContext db)
    {
        var setup = new Setup
        {
            Branches = [new(branch, "Fixture site branch", "Synthetic address", Gstin, "Regular"), new(otherBranch, "Outside scope", "Synthetic address", "")],
            Modules = ["M06", "M07", "M08", "M09", "M10", "M11", "M12", "M13", "M15", "M16", "M18"],
            StartMonth = 4,
            Limits = new(6, 1024 * 1024, 20, 0),
            Series = [new(branch, "GoodsReceipt", "GR", "QA", "{PREFIX}/{FY}/{SEQ:4}"),
                new(branch, "Challan", "DC", "QA", "{PREFIX}/{FY}/{SEQ:4}"),
                new(branch, "Invoice", "INV", "QA", "{PREFIX}/{FY}/{SEQ:4}"),
                new(branch, "Receipt", "RC", "QA", "{PREFIX}/{FY}/{SEQ:4}")],
            M07SupplierWithholdingRules = [new(SupplierCategory, BusinessDate, null, "Exempt", 0m, 0m, "SYNTHETIC-TEST-ONLY")]
        };
        setup.Ledgers = [.. setup.Ledgers, new("purchases", "Purchases", "Expenses"),
            new("fixture-customer-advance", "Fixture customer advances", "Liabilities"),
            new("input-cgst", "Input CGST", "Assets"), new("input-sgst", "Input SGST", "Assets")];
        db.Add(new Tenant { TenantId = tenant, Name = "Synthetic direct supply rehearsal", Plan = "Test", Configuration = OnboardingStore.Encode(setup) });
        db.AddRange(
            new M03Party { TenantId = tenant, PartyId = supplier, LegalName = "Synthetic supplier", Gstin = SupplierGstin, StateCode = "27", TdsCategory = SupplierCategory },
            new M03Party { TenantId = tenant, PartyId = customer, LegalName = "Synthetic builder", StateCode = "27", BillingMode = "PerChallan" },
            new M03PartyRole { TenantId = tenant, PartyId = supplier, RoleCode = "Supplier" },
            new M03PartyRole { TenantId = tenant, PartyId = customer, RoleCode = "Customer" },
            new M03Plant { TenantId = tenant, PlantId = plant, SupplierPartyId = supplier, BranchId = branch, Name = "Synthetic supplier plant", StateCode = "27" },
            new M03Site { TenantId = tenant, SiteId = site, CustomerPartyId = customer, BranchId = branch, Name = "Synthetic delivery site", StateCode = "27" },
            new M03Unit { TenantId = tenant, UnitCode = "M3", Name = "Cubic metre", Symbol = "m³" },
            new M03Product { TenantId = tenant, ProductId = product, Code = "QA-M30", Name = "Synthetic concrete", Category = "RMC", BaseUnitCode = "M3", HsnCode = "382450" },
            new M03TaxRate { TenantId = tenant, TaxRateId = Guid.NewGuid(), HsnCode = "382450", RatePercent = 18m, EffectiveFrom = BusinessDate, IsApproved = true });
        await db.SaveChangesAsync();

        var permissions = new[]
        {
            "m07.purchase_orders.view", "m07.purchase_orders.send", "m07.goods_receipts.view", "m07.goods_receipts.create",
            "m07.goods_receipts.post", "m07.goods_receipts.direct_site", IM07SupplierInvoices.Permission, IM07SupplierPayments.PostPermission,
            "m08.dispatch.view", "m08.trips.plan", "m08.trips.update", "m08.trips.supplier_transport",
            "m06.orders.view", "m10.invoices.view", "m10.invoices.create", "m10.invoices.post", "m11.receipts.view", "m11.receipts.create",
            "m11.receipts.post", "m13.gst.view", "m16.reports.view", "global.view_cost"
        };
        await SeedUser(db, operatorId, branch, permissions);
        await SeedUser(db, otherBranch, otherBranch, permissions);
        await SeedUser(db, supervisorId, branch, ["m08.dispatch.view", "m08.evidence.review"]);
        await SeedUser(db, ownerId, null, ["m06.orders.view", "m07.purchase_orders.view", "m08.dispatch.view", "m08.evidence.review",
            "m09.challans.view", "m10.invoices.view", "m10.invoices.create", "m11.receipts.view", "m12.vouchers.view",
            "m15.dashboard.view", "m18.documents.view", "global.view_cost"]);
        foreach (var (mapping, ledger) in new[] { (M12MappingCodes.Purchases, "purchases"), (M12MappingCodes.Payables, "payables"),
                     (M12MappingCodes.InputCgst, "input-cgst"), (M12MappingCodes.InputSgst, "input-sgst"), (M12MappingCodes.ReceiptBank, "bank"),
                     (M12MappingCodes.Receivables, "receivables"), (M12MappingCodes.Revenue, "sales-revenue"),
                     (M12MappingCodes.CustomerAdvances, "fixture-customer-advance"),
                     (M12MappingCodes.OutputCgst, "output-cgst"), (M12MappingCodes.OutputSgst, "output-sgst") })
            db.Add(new M12LedgerMapping { TenantId = tenant, MappingId = Guid.NewGuid(), BranchId = branch,
                MappingCode = mapping, LedgerCode = ledger, Gstin = Gstin, EffectiveFrom = BusinessDate,
                CreatedByUserId = operatorId, CreatedAt = startedAt });
        db.Add(new M06SalesOrder { TenantId = tenant, SalesOrderId = salesOrder, Number = "QA-SO-01", OrderDate = BusinessDate,
            BranchId = branch, SiteId = site, CustomerPartyId = customer, CustomerNameSnapshot = "Synthetic builder",
            SiteAddressSnapshot = "Synthetic delivery site", SalesOwnerUserId = operatorId, Status = "Confirmed", OrderType = "RMC",
            ConfirmedAt = startedAt, IdempotencyKey = "seed-sales-order" });
        await db.SaveChangesAsync();
        var schedule = Guid.NewGuid();
        var competingSchedule = Guid.NewGuid();
        db.Add(new M06SalesOrderLine { TenantId = tenant, LineId = salesLine, SalesOrderId = salesOrder, ProductId = product,
            ProductNameSnapshot = "Synthetic concrete", ProductCategorySnapshot = "RMC", UnitCode = "M3",
            OrderedQuantity = 20m, Rate = 200m, GstPercent = 18m, TaxableAmount = 4000m, CgstAmount = 360m, SgstAmount = 360m,
            TaxAmount = 720m, Total = 4720m });
        await db.SaveChangesAsync();
        foreach (var scheduleId in new[] { schedule, competingSchedule })
            db.Add(new M06DeliverySchedule { TenantId = tenant, ScheduleId = scheduleId, SalesOrderId = salesOrder,
                SalesOrderLineId = salesLine, ProductId = product, Quantity = 10m, DeliveryDate = BusinessDate, SiteId = site, PreferredPlantId = plant });
        db.Add(new M07PurchaseOrder { TenantId = tenant, PurchaseOrderId = purchaseOrder, Number = "QA-PO-01",
            SupplierPartyId = supplier, SupplierNameSnapshot = "Synthetic supplier", OrderDate = BusinessDate,
            SourceSalesOrderId = salesOrder, BranchId = branch, SiteId = site, CreatedByUserId = operatorId,
            Status = "Approved", SupplierGstinSnapshot = SupplierGstin, ApprovalRequestId = Guid.NewGuid(), IdempotencyKey = "seed-purchase-order" });
        await db.SaveChangesAsync();
        db.Add(new M07PurchaseOrderLine { TenantId = tenant, PurchaseOrderLineId = purchaseLine,
            PurchaseOrderId = purchaseOrder, SourceSalesOrderLineId = salesLine, ProductId = product,
            ProductCodeSnapshot = "QA-M30", ProductNameSnapshot = "Synthetic concrete", ProductCategorySnapshot = "RMC",
            UnitCode = "M3", OrderedQuantity = 10m, Rate = 100m, TaxableAmount = 1000m });
        foreach (var (pourId, scheduleId) in new[] { (pour, schedule), (competingPour, competingSchedule) })
            db.Add(new M08Pour { TenantId = tenant, PourId = pourId, ScheduleId = scheduleId, SalesOrderId = salesOrder,
                SalesOrderLineId = salesLine, ProductId = product, SiteId = site, PlantId = plant, BranchId = branch,
                ProductNameSnapshot = "Synthetic concrete", ProductCategorySnapshot = "RMC", ScheduledQuantity = 10m,
                CreatedByUserId = operatorId, WindowStart = startedAt, WindowEnd = startedAt.AddHours(1), CreatedAt = startedAt });
        await db.SaveChangesAsync();
    }

    private async Task SeedUser(BerynxDbContext db, Guid user, Guid? scopeBranch, string[] permissions)
    {
        var role = Guid.NewGuid();
        var email = Email(user);
        var identity = new M02IdentityUser { Id = Guid.NewGuid(), Email = email, UserName = email, EmailConfirmed = true,
            NormalizedEmail = email.ToUpperInvariant(), NormalizedUserName = email.ToUpperInvariant(), SecurityStamp = Guid.NewGuid().ToString("N") };
        identity.PasswordHash = new PasswordHasher<M02IdentityUser>().HashPassword(identity, password);
        db.Add(identity);
        db.Add(new M02User { TenantId = tenant, UserId = user, IdentityUserId = identity.Id, ProviderSubject = identity.Id.ToString("D"),
            DisplayName = "Synthetic rehearsal user", Email = email, Status = "Active" });
        db.Add(new M02Role { TenantId = tenant, RoleId = role, RoleKey = $"QA{role:N}", Name = "Synthetic direct supply" });
        foreach (var permission in permissions)
        {
            if (!await db.Set<M02PermissionCatalog>().AnyAsync(x => x.PermissionCode == permission))
            {
                var parts = permission.Split('.', 2);
                db.Add(new M02PermissionCatalog { PermissionCode = permission, Module = parts[0], Action = parts[1], Description = permission });
            }
            db.Add(new M02RolePermission { TenantId = tenant, RoleId = role, PermissionCode = permission });
        }
        db.Add(new M02UserRole { TenantId = tenant, AssignmentId = Guid.NewGuid(), UserId = user, RoleId = role,
            ScopeType = scopeBranch.HasValue ? "Branch" : "All", ScopeId = scopeBranch, AssignedAt = startedAt, AssignedBy = "direct-supply-test" });
        await db.SaveChangesAsync();
    }
}
