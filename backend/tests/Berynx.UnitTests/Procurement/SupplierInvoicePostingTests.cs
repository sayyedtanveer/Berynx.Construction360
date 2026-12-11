using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Procurement;

public sealed class SupplierInvoicePostingTests
{
    [TestCase(999, 0)]
    [TestCase(1000, 0)]
    [TestCase(1500, 30)]
    public void Approved_synthetic_threshold_is_exclusive_and_deducts_from_the_configured_gross_basis(decimal gross, decimal expected)
    {
        var rule = new SupplierWithholdingRule("TEST", new(2026, 12, 1), null, "GrossAbovePaymentThreshold", 1000m, 2m, "Fixture only");
        Assert.That(SupplierSettlementPolicy.CalculateWithholding(rule, gross), Is.EqualTo(expected));
    }

    [TestCase(30, null)]
    [TestCase(31, "Amber")]
    [TestCase(39, "Amber")]
    [TestCase(40, "Red")]
    [TestCase(45, "Breach")]
    public void Supplier_msme_bands_follow_the_approved_ageing_boundaries(int days, string? expected) =>
        Assert.That(SupplierSettlementPolicy.MsmeAgeBand(days), Is.EqualTo(expected));

    [Test]
    public void Open_payables_query_translates_branch_and_own_scopes_and_excludes_reversed_vouchers_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var sql = EfProcurementReadStore.OpenPayables(db, Guid.NewGuid(), new DateOnly(2026, 12, 10),
                [("Branch", Guid.NewGuid())], [("Own", null)])
            .Where(x => x.IsOverdue && x.IsMsme).OrderBy(x => x.DueDate).Take(25).ToQueryString();

        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("CreatedByUserId")
            .And.Contain("DueDate").And.Contain("IsMsme").And.Contain("NOT EXISTS")
            .And.Contain("ReversalOfVoucherId").And.Contain("SourceEntityId").And.Contain("LIMIT"));
    }

    [Test]
    public void Statement_source_translates_tenant_branch_supplier_and_original_voucher_constraints_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var from = new DateOnly(2026, 12, 1);
        var query = EfProcurementReadStore.SupplierStatementLines(db, Guid.NewGuid(), Guid.NewGuid());
        var sql = query.Where(x => x.Date >= from).GroupBy(x => 1)
            .Select(x => new { Count = x.Count(), Debit = x.Sum(y => y.Debit), Credit = x.Sum(y => y.Credit) }).ToQueryString();
        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("PartyId")
            .And.Contain("SourceEntityId").And.Contain("JournalId").And.Contain("ReversalJournalId")
            .And.Contain("ReversalOfVoucherId").And.Contain("GROUP BY"));
    }

    [Test]
    public void A_branch_statement_requires_whole_branch_authority_and_retains_negative_advances()
    {
        var branch = Guid.NewGuid();
        Assert.That(SupplierStatementHandler.CoversBranch([("Own", branch), ("Branch", Guid.NewGuid())], branch), Is.False);
        Assert.That(SupplierStatementHandler.CoversBranch([("Branch", branch)], branch), Is.True);
        Assert.That(SupplierStatementHandler.CoversBranch([("All", null)], branch), Is.True);

        var date = new DateOnly(2026, 12, 10);
        var statement = new SupplierStatement("Branch", "Supplier", date, date, 100m, 150m, 20m,
            new(date, 1m, 2m, 3m, 4m, 5m), 0, 1, 25, []);
        Assert.That(statement.Closing, Is.EqualTo(-30m));
        Assert.That(statement.Ageing.Total, Is.EqualTo(15m));
    }

    [Test]
    public void Remaining_receipt_quantity_excludes_damage_shortage_and_prior_bills()
    {
        Assert.That(SupplierSettlementPolicy.RemainingAcceptedQuantity(10, 2, 1, 3.25m), Is.EqualTo(3.75m));
        Assert.That(SupplierSettlementPolicy.RemainingAcceptedQuantity(10, 2, 1, 9), Is.Zero);
        Assert.That(() => SupplierSettlementPolicy.RemainingAcceptedQuantity(10, 9, 2, 0),
            Throws.InvalidOperationException);
    }

    [Test]
    public void Local_components_round_independently_and_interstate_uses_only_integrated_gst()
    {
        Assert.That(SupplierSettlementPolicy.SupplierInvoiceTax(100.50m, 18, false), Is.EqualTo((9.05m, 9.05m, 0m)));
        Assert.That(SupplierSettlementPolicy.SupplierInvoiceTax(100.50m, 18, true), Is.EqualTo((0m, 0m, 18.09m)));
    }

    [Test]
    public void Input_tax_mapping_uses_asset_accounts_and_supplier_payables_use_liabilities()
    {
        Assert.DoesNotThrow(() => M12LedgerMappingRules.RequireLedgerGroup(M12MappingCodes.InputCgst, "Current Asset"));
        Assert.DoesNotThrow(() => M12LedgerMappingRules.RequireLedgerGroup(M12MappingCodes.Payables, "Current Liability"));
        Assert.That(() => M12LedgerMappingRules.RequireLedgerGroup(M12MappingCodes.InputIgst, "Operating Expense"),
            Throws.InvalidOperationException);
    }

    [Test]
    public void Historical_estimate_query_translates_tenant_branch_units_and_verified_postings_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var product = Guid.NewGuid();
        var sql = PurchaseCostEvidence.RecentRates(db, Guid.NewGuid(), DateTimeOffset.UtcNow)
            .Where(x => x.ProductId == product && x.Unit == "MT").Take(1).ToQueryString();

        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("UnitCode")
            .And.Contain("SubmissionFingerprint").And.Contain("ReversalOfVoucherId").And.Contain("LIMIT"));
    }
}
