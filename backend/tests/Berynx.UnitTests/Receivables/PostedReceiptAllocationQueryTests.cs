using Berynx.Api.Receivables;
using Berynx.Application.Receivables;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Receivables;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Receivables;

[TestFixture]
public sealed class PostedReceiptAllocationQueryTests
{
    [Test]
    public void Build_translates_posted_receipt_join_and_grouping_with_tenant_filters()
    {
        using var db = CreateContext();

        var sql = PostedReceiptAllocationQuery.Build(db).ToQueryString();

        StringAssert.Contains("m11_receipt_allocation", sql);
        StringAssert.Contains("m11_receipt", sql);
        StringAssert.Contains("JOIN", sql);
        StringAssert.Contains("GROUP BY", sql);
        StringAssert.Contains("sum(", sql.ToLowerInvariant());
        StringAssert.Contains("Posted", sql);
        Assert.That(sql.Split("TenantId").Length - 1, Is.GreaterThanOrEqualTo(3),
            "The grouped allocation query must retain tenant predicates on both source sets and the join.");
    }

    [Test]
    public void Open_invoice_query_translates_customer_branch_and_posted_state_scope()
    {
        using var db = CreateContext();
        var customerId = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes = [("Branch", branchId)];

        var sql = M11OpenInvoiceQuery.Build(db, customerId, branchId, scopes).ToQueryString();

        StringAssert.Contains("m10_invoice", sql);
        StringAssert.Contains("CustomerPartyId", sql);
        StringAssert.Contains("BranchId", sql);
        StringAssert.Contains("Posted", sql);
        StringAssert.Contains("TenantId", sql);
    }

    [Test]
    public void Receipt_allocation_model_keeps_tenant_invoice_and_receipt_indexes_and_relationships()
    {
        using var db = CreateContext();
        var entity = db.Model.FindEntityType(typeof(M11ReceiptAllocation))!;
        var indexes = entity.GetIndexes().Select(index =>
            index.Properties.Select(property => property.Name).ToArray()).ToArray();

        Assert.That(indexes.Select(index => string.Join(",", index)),
            Does.Contain($"{nameof(M11ReceiptAllocation.TenantId)},{nameof(M11ReceiptAllocation.ReceiptId)}"));
        Assert.That(indexes.Select(index => string.Join(",", index)),
            Does.Contain($"{nameof(M11ReceiptAllocation.TenantId)},{nameof(M11ReceiptAllocation.InvoiceId)}"));
        Assert.That(entity.GetForeignKeys().SelectMany(key => key.Properties)
            .Select(property => property.Name), Does.Contain(nameof(M11ReceiptAllocation.TenantId)));
    }

    [Test]
    public void Customer_statement_translates_source_voucher_reversals_and_party_lines_offline()
    {
        using var db = CreateContext();
        var branch = Guid.NewGuid();
        var query = EfReceivablesReadStore.StatementMovements(db, Guid.NewGuid(), branch, [("Branch", branch)]);
        var sql = query.Where(x => x.Date <= new DateOnly(2026, 12, 10)).OrderBy(x => x.Date).ToQueryString();
        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("ReversalOfVoucherId")
            .And.Contain("VoucherDate").And.Contain("WriteOffVoucherId").And.Contain("CustomerPartyId")
            .And.Contain("PartyId").And.Contain("GROUP BY"));
    }

    [TestCase(true, "m11_receipt", "ReceiptId")]
    [TestCase(false, "m11_note", "NoteId")]
    public void Record_read_filters_the_exact_id_by_tenant_and_branch_and_omits_internal_fields(
        bool receipt, string tableName, string idColumn)
    {
        using var db = CreateContext();
        var id = Guid.NewGuid();
        var branchId = Guid.NewGuid();
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes = [("Branch", branchId)];
        var sql = receipt
            ? EfReceivablesReadStore.ReceiptRecordQuery(db, id, scopes).ToQueryString()
            : EfReceivablesReadStore.NoteRecordQuery(db, id, scopes).ToQueryString();

        Assert.That(sql, Does.Contain(tableName).And.Contain($"\"{idColumn}\"")
            .And.Contain("\"TenantId\"").And.Contain("\"BranchId\"").And.Contain("\"CancellationReason\""));
        Assert.That(sql, Does.Not.Contain("\"BankReference\"").And.Not.Contain("\"ReferenceNumber\"")
            .And.Not.Contain("\"IdempotencyKey\""));
    }

    [Test]
    public void Refund_replay_checks_the_canonical_source_and_frozen_request_audit()
    {
        using var db = CreateContext();
        var receipt = new M11Receipt { ReceiptId = Guid.NewGuid(), TenantId = Guid.NewGuid(), BranchId = Guid.NewGuid() };
        var request = new M11AdvanceRefundRequest(1, 18.23m, "Bank transfer", new DateOnly(2026, 12, 10), " Refund approved ", "refund-test");
        var prior = new M12Voucher
        {
            VoucherId = Guid.NewGuid(), TenantId = receipt.TenantId, BranchId = receipt.BranchId,
            SourceModule = "M11", SourceEntityId = receipt.ReceiptId, VoucherType = "Payment", Status = "Posted",
            VoucherDate = request.RefundDate, IdempotencyKey = request.IdempotencyKey,
            TotalDebit = request.Amount, TotalCredit = request.Amount
        };
        Assert.That(EfReceivablesWriteStore.MatchesRefundVoucher(prior, receipt, request with { Version = 3 }), Is.True);
        Assert.That(EfReceivablesWriteStore.MatchesRefundVoucher(prior, receipt, request with { Amount = 18.24m }), Is.False);
        Assert.That(EfReceivablesWriteStore.MatchesRefundVoucher(prior, receipt, request with { RefundDate = request.RefundDate.AddDays(1) }), Is.False);
        prior.BranchId = Guid.NewGuid();
        Assert.That(EfReceivablesWriteStore.MatchesRefundVoucher(prior, receipt, request), Is.False);

        var replayAudit = EfReceivablesWriteStore.RefundAuditQuery(db, receipt, prior.VoucherId, request).ToQueryString();
        Assert.That(replayAudit, Does.Contain("\"ReceiptId\"").And.Contain("\"TenantId\"")
            .And.Contain("@>").And.Contain("Advance refunded").And.Contain(prior.VoucherId.ToString())
            .And.Contain("18.23").And.Contain("Bank transfer").And.Contain("Refund approved"));
    }

    private static BerynxDbContext CreateContext()
    {
        var tenantId = Guid.NewGuid();
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(context => context.TenantId).Returns(tenantId);
        var options = new DbContextOptionsBuilder<BerynxDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=translation_only;Username=unused;Password=unused")
            .Options;
        return new BerynxDbContext(options, tenant.Object);
    }
}
