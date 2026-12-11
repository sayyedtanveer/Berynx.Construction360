using Berynx.Domain.Receivables;
using NUnit.Framework;

namespace Berynx.UnitTests.Receivables;

[TestFixture]
public sealed class M11RulesTests
{
    [Test]
    public void Settlement_permissions_require_all_scope_or_the_same_branch()
    {
        var branch = Guid.NewGuid();
        Assert.That(M11Rules.CanAccessBranch([("Branch", branch)], branch), Is.True);
        Assert.That(M11Rules.CanAccessBranch([("All", null)], branch), Is.True);
        Assert.That(M11Rules.CanAccessBranch([("Branch", Guid.NewGuid()), ("Plant", branch)], branch), Is.False);
        Assert.That(M11Rules.CanAccessBranch([], branch), Is.False);
    }

    [Test]
    public void Write_off_requires_a_positive_exact_currency_amount_and_reason()
    {
        Assert.That(M11Rules.ValidWriteOff(2.01m, "Approved loss"), Is.True);
        Assert.That(M11Rules.ValidWriteOff(2.011m, "Approved loss"), Is.False);
        Assert.That(M11Rules.ValidWriteOff(0, "Approved loss"), Is.False);
        Assert.That(M11Rules.ValidWriteOff(1, " "), Is.False);
    }

    [Test]
    public void Bad_debt_mapping_requires_an_expense_account()
    {
        var code = Berynx.Domain.Accounting.M12MappingCodes.BadDebtsNoGstAdjustment;
        Assert.DoesNotThrow(() => Berynx.Domain.Accounting.M12LedgerMappingRules.RequireLedgerGroup(code, "Expense"));
        Assert.Throws<InvalidOperationException>(() => Berynx.Domain.Accounting.M12LedgerMappingRules.RequireLedgerGroup(code, "Asset"));
    }

    [Test]
    public void Auto_allocate_applies_oldest_first_and_preserves_excess_as_advance()
    {
        var oldest = Guid.NewGuid();
        var newer = Guid.NewGuid();
        var result = M11Rules.AutoAllocateOldestFirst(
            [new(newer, new DateOnly(2026, 2, 1), 40m), new(oldest, new DateOnly(2026, 1, 1), 30m)],
            100m);
        Assert.That(result.Allocations, Is.EqualTo(new[] { new M11Allocation(oldest, 30m), new M11Allocation(newer, 40m) }));
        Assert.That(result.Advance, Is.EqualTo(30m));
    }

    [Test]
    public void Allocations_cannot_exceed_receipt_amount() =>
        Assert.Throws<InvalidOperationException>(() => M11Rules.ValidateAndGetAdvance(100m, [60m, 50m]));

    [Test]
    public void Empty_receipt_allocations_remain_an_advance_and_invalid_amounts_are_rejected()
    {
        Assert.That(M11Rules.ValidateAndGetAdvance(100m, []), Is.EqualTo(100m));
        Assert.Throws<ArgumentOutOfRangeException>(() => M11Rules.ValidateAndGetAdvance(0m, []));
        Assert.Throws<InvalidOperationException>(() => M11Rules.ValidateAndGetAdvance(100m, [-1m]));
    }

    [Test]
    public void Allocation_requires_posted_invoice_and_sufficient_balance() =>
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequirePostedInvoice("Draft", 100m, 50m));

    [Test]
    public void Receipt_posting_requires_a_supported_settled_method_and_exact_allocation_reconciliation()
    {
        Assert.DoesNotThrow(() => M11Rules.RequirePostableReceipt(
            "Bank transfer", 100m, 5m, 2m, 90m, 10m));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequirePostableReceipt(
            "Bank transfer", 100m, 5m, 2m, 80m, 10m));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequirePostableReceipt(
            "Cheque", 100m, 0m, 0m, 100m, 0m));
    }

    [Test]
    public void Receipt_advance_is_amount_less_than_allocations()
    {
        Assert.That(M11Rules.ValidateAndGetAdvance(100m, [70m]), Is.EqualTo(30m));
    }

    [Test]
    public void Receipt_cancellation_requires_reason_voucher_and_unrefunded_advance()
    {
        Assert.DoesNotThrow(() => M11Rules.RequireCancellableReceipt("Draft", false, 0m, "Entered in error"));
        Assert.DoesNotThrow(() => M11Rules.RequireCancellableReceipt("Posted", true, 0m, "Wrong customer"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireCancellableReceipt("Posted", true, 0m, ""));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireCancellableReceipt("Posted", false, 0m, "No voucher"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireCancellableReceipt("Posted", true, 50m, "Refunded"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireCancellableReceipt("Cancelled", true, 0m, "Already cancelled"));
    }

    [Test]
    public void Cheque_lifecycle_enforces_deposit_clear_and_bounce_rules()
    {
        Assert.DoesNotThrow(() => M11Rules.RequireValidChequeAction("Post-dated cheque", "Draft", "Held", "Deposit", null));
        Assert.DoesNotThrow(() => M11Rules.RequireValidChequeAction("Cheque", "Draft", "Deposited", "Clear", null));
        Assert.DoesNotThrow(() => M11Rules.RequireValidChequeAction("Cheque", "Posted", "Cleared", "Bounce", "Insufficient funds"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidChequeAction("Cash", "Draft", null, "Deposit", null));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidChequeAction("Cheque", "Draft", "Received", "Clear", null));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidChequeAction("Cheque", "Draft", "Deposited", "Bounce", ""));
    }

    [Test]
    public void Advance_refund_validates_posted_status_method_and_available_balance()
    {
        Assert.DoesNotThrow(() => M11Rules.RequireValidAdvanceRefund("Posted", 500m, 100m, 400m, "Bank transfer", "Customer closed"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidAdvanceRefund("Draft", 500m, 0m, 100m, "Cash", "Reason"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidAdvanceRefund("Posted", 500m, 100m, 401m, "Cash", "Over"));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidAdvanceRefund("Posted", 500m, 0m, 100m, "UPI", "Bad method"));
    }

    [Test]
    public void Credit_and_debit_notes_validate_rules_and_compute_gst_with_roundoff()
    {
        var intra = M11Rules.CalculateNoteAmounts(1000m, 18m, "CGST+SGST");
        Assert.That(intra, Is.EqualTo((1000m, 90m, 90m, 0m, 0m, 1180m)));

        var inter = M11Rules.CalculateNoteAmounts(1000m, 18m, "IGST");
        Assert.That(inter, Is.EqualTo((1000m, 0m, 0m, 180m, 0m, 1180m)));

        var exempt = M11Rules.CalculateNoteAmounts(500m, 18m, "Exempt");
        Assert.That(exempt, Is.EqualTo((500m, 0m, 0m, 0m, 0m, 500m)));

        Assert.DoesNotThrow(() => M11Rules.RequireValidNoteDraft("CreditNote", "RateDifference", "Agreed discount", Guid.NewGuid(), 100m, 18m));
        Assert.Throws<InvalidOperationException>(() => M11Rules.RequireValidNoteDraft("CreditNote", "RateDifference", "No inv", null, 100m, 18m));
        Assert.DoesNotThrow(() => M11Rules.RequireValidNoteDraft("DebitNote", "BounceCharge", "Cheque bounced", null, 500m, 0m));
    }
}
