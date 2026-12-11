using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Gst;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Gst;

public sealed class PurchaseTaxEvidenceTests
{
    [TestCase("CreditNote", false, -18)]
    [TestCase("CreditNote", true, 18)]
    [TestCase("DebitNote", false, 18)]
    [TestCase("DebitNote", true, -18)]
    public void Notes_and_their_reversals_keep_the_voucher_date_and_signed_tax(string type, bool reversal, int tax)
    {
        var postingDate = new DateOnly(2026, 12, 1);
        var original = reversal ? Guid.NewGuid() : (Guid?)null;
        var movement = GstOutwardSources.ToMovement(new GstOutwardSources.NotePosting(
            new M11Note { NoteType = type, NoteDate = postingDate.AddMonths(-1), TaxableAmount = 100m, CgstAmount = 9m, SgstAmount = 9m },
            new M12Voucher { VoucherDate = postingDate, ReversalOfVoucherId = original }, Guid.NewGuid(), "INV-001"));
        Assert.That(movement.OutputTax, Is.EqualTo(tax));
        Assert.That(movement.VoucherDate, Is.EqualTo(postingDate));
        Assert.That(movement.ReversalOfVoucherId, Is.EqualTo(original));
    }

    [Test]
    public void Cancelled_invoice_snapshot_keeps_the_original_and_posts_a_signed_offset()
    {
        var originalDate = new DateOnly(2026, 11, 10);
        var voucher = new M12Voucher { VoucherId = Guid.NewGuid(), VoucherDate = originalDate };
        var invoice = new M10Invoice { Status = "Cancelled", TaxableAmount = 100m, IgstAmount = 18m, InvoiceDate = originalDate };
        var original = GstOutwardSources.ToMovement(new GstOutwardSources.InvoicePosting(invoice, voucher));
        var offset = GstOutwardSources.ToMovement(new GstOutwardSources.InvoicePosting(invoice,
            new M12Voucher { VoucherDate = originalDate.AddMonths(1), ReversalOfVoucherId = voucher.VoucherId }));
        Assert.That(original.OutputTax, Is.EqualTo(18m));
        Assert.That(offset.OutputTax, Is.EqualTo(-18m));
        Assert.That(offset.VoucherDate, Is.EqualTo(originalDate.AddMonths(1)));
    }

    [Test]
    public void Reversal_invoice_lines_match_the_signed_period_and_exclude_note_amounts()
    {
        var invoice = new M10Invoice { InvoiceId = Guid.NewGuid(), TaxableAmount = 100m, IgstAmount = 18m };
        var voucher = new M12Voucher { VoucherId = Guid.NewGuid(), ReversalOfVoucherId = Guid.NewGuid() };
        var reversal = GstOutwardSources.ToMovement(new GstOutwardSources.InvoicePosting(invoice, voucher));
        var note = GstOutwardSources.ToMovement(new GstOutwardSources.NotePosting(
            new M11Note { NoteType = "DebitNote", TaxableAmount = 50m, IgstAmount = 9m }, new M12Voucher(), invoice.InvoiceId, "INV-001"));
        var line = new M10InvoiceLine { InvoiceId = invoice.InvoiceId, HsnCodeSnapshot = "3824", Quantity = 2, TaxableAmount = 100m, IgstAmount = 18m };
        var charge = new M10InvoiceCharge { InvoiceId = invoice.InvoiceId, SacCode = "9965", TaxableAmount = 25m, IgstAmount = 4.50m };
        var waived = new M10InvoiceCharge { InvoiceId = invoice.InvoiceId, IsWaived = true, TaxableAmount = 50m, IgstAmount = 9m };
        var evidence = new GstOutwardSources.PeriodEvidence([], [line], [reversal, note], [], 2, [charge, waived]);

        var signed = GstOutwardSources.SignedInvoiceLines(evidence).Single();
        Assert.That(signed.VoucherId, Is.EqualTo(voucher.VoucherId));
        Assert.That(signed.Quantity, Is.EqualTo(-2m));
        Assert.That(signed.IgstAmount, Is.EqualTo(-18m));
        var signedCharge = GstOutwardSources.SignedInvoiceCharges(evidence).Single();
        Assert.That(signedCharge.VoucherId, Is.EqualTo(voucher.VoucherId));
        Assert.That(signedCharge.SacCode, Is.EqualTo("9965"));
        Assert.That(signedCharge.IgstAmount, Is.EqualTo(-4.50m));
        Assert.That(evidence.Totals.Igst, Is.EqualTo(-9m));
    }

    [Test]
    public void Outward_queries_translate_voucher_scope_and_exact_original_links()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var period = GstOutwardSources.PeriodVouchers(db, new(2026, 12, 1), new(2026, 12, 31), [("Branch", Guid.NewGuid())]);
        foreach (var sql in new[] { GstOutwardSources.InvoicePostings(db, period).ToQueryString(), GstOutwardSources.NotePostings(db, period).ToQueryString() })
            Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("VoucherDate")
                .And.Contain("ReversalOfVoucherId").And.Contain("SourceEntityId").And.Contain("TotalDebit"));
        Assert.That(GstOutwardSources.NotePostings(db, period).ToQueryString(), Does.Contain("LEFT JOIN").And.Contain("CustomerPartyId"));
    }

    [Test]
    public void Ageing_review_translates_current_open_bills_and_receipted_eligible_lines_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var sql = EfGstReadStore.OutstandingPurchaseTaxReview(db, new(2026, 12, 10),
                [("Branch", Guid.NewGuid())]).OrderBy(x => x.InvoiceDate).Take(100).ToQueryString();
        Assert.That(sql, Does.Contain("@cutoff").And.Contain("PaidAmount").And.Contain("ItcEligible")
            .And.Contain("GoodsReceiptLineId").And.Contain("BranchId").And.Contain("NOT EXISTS"));
    }

    [Test]
    public void Booked_tax_query_translates_period_branch_and_signed_reversals_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var sql = EfGstReadStore.PurchaseTaxSources(db, new(2026, 12, 1), new(2026, 12, 31),
            [("Branch", Guid.NewGuid())]).ToQueryString();

        Assert.That(sql, Does.Contain("TenantId").And.Contain("BranchId").And.Contain("VoucherDate")
            .And.Contain("ReversalOfVoucherId").And.Contain("ItcEligible").And.Contain("TaxAmount")
            .And.Contain("SupplierNameSnapshot").And.Contain("sum(").And.Contain("ELSE -1").And.Contain("GROUP BY"));
    }

    [Test]
    public void Review_notes_can_only_join_to_an_invoice_in_the_requested_scope()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);
        var branch = Guid.NewGuid();
        var visible = db.Set<M10Invoice>().Where(x => x.BranchId == branch && x.Status == "Posted");
        var sql = EfGstReadStore.ReviewedExceptions(db, visible, new(2026, 12, 1)).ToQueryString();
        Assert.That(sql, Does.Contain("INNER JOIN").And.Contain("TenantId").And.Contain("InvoiceId")
            .And.Contain("BranchId").And.Contain("Posted"));
    }

    [Test]
    public void Booked_register_export_intersects_full_view_and_export_scope()
    {
        var branch = Guid.NewGuid();
        var other = Guid.NewGuid();
        Assert.That(EfGstReadStore.IntersectBranchScopes([("All", null)], [("Branch", branch)]),
            Is.EqualTo(new[] { ("Branch", (Guid?)branch) }));
        Assert.That(EfGstReadStore.IntersectBranchScopes([("Branch", branch), ("Own", null)], [("Branch", other)]), Is.Empty);
        Assert.That(EfGstReadStore.IntersectBranchScopes([("Own", null)], [("All", null)]), Is.Empty);
    }
}
