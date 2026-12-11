using Berynx.Application.Common;
using Berynx.Application.Reports;
using Berynx.Application.Reports.Queries;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Receivables;
using Berynx.Infrastructure.Reports;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Receivables;

public sealed class ReceivableAgeingTests
{
    [TestCase(-1, ReceivableAgeing.Current)]
    [TestCase(0, ReceivableAgeing.Current)]
    [TestCase(1, ReceivableAgeing.Days1To30)]
    [TestCase(30, ReceivableAgeing.Days1To30)]
    [TestCase(31, ReceivableAgeing.Days31To60)]
    [TestCase(60, ReceivableAgeing.Days31To60)]
    [TestCase(61, ReceivableAgeing.Days61To90)]
    [TestCase(90, ReceivableAgeing.Days61To90)]
    [TestCase(91, ReceivableAgeing.DaysOver90)]
    [TestCase(null, ReceivableAgeing.NoDueDate)]
    public void Due_dates_use_non_overlapping_ageing_buckets(int? days, string bucket)
    {
        var today = new DateOnly(2026, 12, 10);
        Assert.That(ReceivableAgeing.Bucket(today, days.HasValue ? today.AddDays(-days.Value) : null), Is.EqualTo(bucket));
    }

    [Test]
    public void Report_totals_and_exact_links_use_only_rows_from_the_selected_bucket()
    {
        var today = new DateOnly(2026, 12, 10);
        var branch = Guid.NewGuid();
        var included = Guid.NewGuid();
        EfReceivablesReadStore.OpenInvoice[] invoices =
        [
            new(included, "INV-01", today.AddDays(-42), today.AddDays(-31), branch, "Customer", 100, 64.55m),
            new(Guid.NewGuid(), "INV-02", today.AddDays(-25), today, branch, "Customer", 90, 90)
        ];
        var result = EfReportsReadStore.BuildReceivableAgeing(invoices, today, ReceivableAgeing.Days31To60);
        Assert.That(result.Rows.Single()["Outstanding"], Is.EqualTo(64.55m));
        Assert.That(result.SourceRecordIds, Is.EqualTo(new[] { included }));
        Assert.That(result.Totals["Outstanding"], Is.EqualTo(64.55m));
    }

    [Test]
    public void As_of_query_compares_posting_dates_and_uses_exact_tenant_branch_and_party_links()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var branch = Guid.NewGuid();
        var sql = ReceivableAgeingQuery.Build(db, new DateOnly(2026, 12, 1), Guid.NewGuid(), branch, [("Branch", branch)])
            .ToQueryString();
        Assert.That(sql, Does.Contain("VoucherDate").And.Contain("SourceEntityId").And.Contain("ReversalOfVoucherId")
            .And.Contain("NOT EXISTS").And.Contain("TenantId").And.Contain("BranchId").And.Contain("CustomerPartyId")
            .And.Contain("WriteOffInvoiceId").And.Contain("VoucherId").And.Contain("sum("));
        var briefingSql = ReceivableAgeingQuery.Build(db, new DateOnly(2026, 12, 1), null, branch,
            [("Branch", branch)], onlyPastDue: true).Take(20).ToQueryString();
        Assert.That(briefingSql, Does.Contain("DueDate\" <").And.Contain("ORDER BY").And.Contain("LIMIT"));
    }

    [Test]
    public async Task Csv_exports_the_displayed_result_and_rejects_a_later_change_before_auditing()
    {
        const string code = "R-S03";
        var day = new DateOnly(2026, 12, 10);
        var user = new M02User { UserId = Guid.NewGuid(), TenantId = Guid.NewGuid() };
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes = [("All", null)];
        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(default)).ReturnsAsync(user);
        access.Setup(x => x.Scopes(user.UserId, It.IsAny<string>(), default)).ReturnsAsync(scopes);
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(user.TenantId);
        var read = new Mock<IReportsReadStore>();
        var audit = new Mock<IReportsWriteStore>();
        var outstanding = 100m;
        read.Setup(x => x.BuildReportAsync(code, day, day, null, null, null, null, null, null, user.UserId, scopes, default))
            .ReturnsAsync(() => new M16ReportResult(code, day, day, DateTimeOffset.UtcNow,
                ["Outstanding"], [new Dictionary<string, object?> { ["Outstanding"] = outstanding }],
                new Dictionary<string, object?> { ["Outstanding"] = outstanding }));
        var handler = new ReportQueryHandlers(access.Object, tenant.Object, read.Object, audit.Object);

        var result = await handler.Handle(new GetReportQuery(code, day, day, null, null, null, null), default);
        Assert.That(result?.SnapshotToken, Is.Not.Null.And.Not.Empty);
        var export = new ExportReportCsvQuery(code, day, day, null, null, null, null, Snapshot: result!.SnapshotToken);
        Assert.That(await handler.Handle(export, default), Is.Not.Null);
        outstanding = 60m;

        await Assert.ThrowsAsync<ReportSnapshotChangedException>(() => handler.Handle(export, default));
        audit.Verify(x => x.LogExportAsync(user.TenantId, user.UserId, code, day, day,
            null, null, null, null, null, null, 1, default), Times.Once);
    }

    [TestCase(" =1", "\"' =1\"")]
    [TestCase("＠text", "\"'＠text\"")]
    [TestCase("Normal \"name\"", "\"Normal \"\"name\"\"\"")]
    public void Exports_quote_text_and_preserve_literal_values(string input, string expected) =>
        Assert.That(CsvField.QuoteText(input), Is.EqualTo(expected));
}
