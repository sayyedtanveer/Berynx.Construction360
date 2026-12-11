using Berynx.Application.Reports;
using Berynx.Application.Reports.Queries;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Reports;

public sealed class GoodsReceivedNotBilledTests
{
    [Test]
    public void Reports_only_unbilled_accepted_quantity_at_frozen_rate_and_links_receipt()
    {
        var asOf = new DateOnly(2026, 12, 10);
        var id = Guid.NewGuid();
        var item = new GoodsReceivedNotBilledQuery.ReceiptLine(id, "GRN-1", asOf.AddDays(-7), "Supplier",
            "Aggregate", "TON", 10m, 1m, 2m, 4m, 10.125m);
        var result = GoodsReceivedNotBilledQuery.Report([item, item with { ReceiptId = Guid.NewGuid(), Billed = 7m }], asOf);
        var row = result.Rows.Single();

        Assert.That(row["Unbilled quantity"], Is.EqualTo(3m));
        Assert.That(row["Age days"], Is.EqualTo(7));
        Assert.That(result.SourceRecordIds, Is.EqualTo(new[] { id }));
        Assert.That(result.Totals["Value at PO rate (excl. GST)"], Is.EqualTo(30.38m));
    }

    [Test]
    public void Query_translates_tenant_branch_receipt_matching_and_dated_reversal()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var branch = Guid.NewGuid();

        var sql = GoodsReceivedNotBilledQuery.Build(db, new DateOnly(2026, 12, 10), branch, Guid.NewGuid(),
            new("Supply %", "Cement", 15), [("Branch", branch)]).ToQueryString();

        Assert.That(sql, Does.Contain("GoodsReceiptLineId").And.Contain("PurchaseOrderLineId")
            .And.Contain("TenantId").And.Contain("BranchId").And.Contain("SupplierPartyId")
            .And.Contain("ReceiptDate").And.Contain("VoucherDate").And.Contain("ReversalOfVoucherId")
            .And.Contain("SubmissionFingerprint").And.Contain("TotalDebit").And.Contain("TotalCredit")
            .And.Contain("NOT EXISTS").And.Contain("sum("));
    }

    [Test]
    public async Task Rejects_a_branch_without_common_report_receipt_and_cost_access()
    {
        var user = new M02User { UserId = Guid.NewGuid(), TenantId = Guid.NewGuid() };
        var receiptBranch = Guid.NewGuid();
        var costBranch = Guid.NewGuid();
        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(default)).ReturnsAsync(user);
        access.Setup(x => x.Scopes(user.UserId, "m16.reports.view", default)).ReturnsAsync([("All", null)]);
        access.Setup(x => x.Scopes(user.UserId, "m07.goods_receipts.view", default)).ReturnsAsync([("Branch", receiptBranch)]);
        access.Setup(x => x.Scopes(user.UserId, "global.view_cost", default)).ReturnsAsync([("Branch", costBranch)]);
        var read = new Mock<IReportsReadStore>(MockBehavior.Strict);
        var handler = new ReportQueryHandlers(access.Object, Mock.Of<ICurrentTenantContext>(), read.Object, Mock.Of<IReportsWriteStore>());

        var result = await handler.Handle(new GetReportQuery(GoodsReceivedNotBilledFilter.ReportCode, null, null,
            receiptBranch, null, null, null), default);

        Assert.That(result, Is.Null);
        read.VerifyNoOtherCalls();
    }
}
