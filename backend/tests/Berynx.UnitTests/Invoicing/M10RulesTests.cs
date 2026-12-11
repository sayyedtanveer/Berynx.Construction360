using Berynx.Domain.Invoicing;
using NUnit.Framework;

namespace Berynx.UnitTests.Invoicing;

[TestFixture]
public sealed class M10RulesTests
{
    [TestCase("27", "27", "CGST+SGST")]
    [TestCase("27", "29", "IGST")]
    public void Tax_treatment_uses_delivery_state_and_branch_state(string site, string branch, string expected) =>
        Assert.That(M10Rules.TaxTreatment(site, branch), Is.EqualTo(expected));

    [Test]
    public void Missing_place_of_supply_state_fails_closed() =>
        Assert.Throws<InvalidOperationException>(() => M10Rules.TaxTreatment("", "27"));

    [Test]
    public void Invoice_quantity_cannot_exceed_delivered_unbilled_quantity() =>
        Assert.Throws<InvalidOperationException>(() => M10Rules.ValidateDeliveredQuantity(10m, 8m, 3m));

    [Test]
    public void Draft_round_off_is_nearest_rupee_and_under_one_rupee() =>
        Assert.That(Math.Abs(M10Rules.RoundOff(999.60m)), Is.LessThanOrEqualTo(1m));

    [Test]
    public void Collection_status_uses_posted_allocations_and_due_date_only_for_posted_invoices()
    {
        var today = new DateOnly(2026, 6, 10);
        var due = today.AddDays(-1);
        Assert.That(M10Rules.CollectionStatus("Draft", due, 100m, 0m, today), Is.EqualTo("Draft"));
        Assert.That(M10Rules.CollectionStatus("Posted", null, 100m, 0m, today), Is.EqualTo("Open"));
        Assert.That(M10Rules.CollectionStatus("Posted", due, 100m, 25m, today), Is.EqualTo("Overdue"));
        Assert.That(M10Rules.CollectionStatus("Posted", due, 100m, 100m, today), Is.EqualTo("Paid"));
        Assert.That(M10Rules.CollectionStatus("Posted", due, 100m, 110m, today), Is.EqualTo("Paid"));
        Assert.That(M10Rules.Outstanding(100m, 25m), Is.EqualTo(75m));
        Assert.That(M10Rules.Outstanding(100m, 110m), Is.Zero);
    }

    [Test]
    public void Outstanding_rejects_negative_invoice_or_allocation_values()
    {
        Assert.Throws<InvalidOperationException>(() => M10Rules.Outstanding(-1m, 0m));
        Assert.Throws<InvalidOperationException>(() => M10Rules.Outstanding(1m, -1m));
    }

    [Test]
    public void Unverified_challan_is_not_invoiceable_without_approval_flow() =>
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequireInvoiceableChallan("Unverified", false));

    [Test]
    public void Invoice_posting_rejects_unresolved_tax_type_and_non_draft_state()
    {
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequirePostableInvoice(
            "Draft", "Unresolved", false, 100m, 100m, 0m, 0m, 0m, 0m));
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequirePostableInvoice(
            "Cancelled", "Tax invoice", false, 100m, 100m, 0m, 0m, 0m, 0m));
    }

    [Test]
    public void Bill_of_supply_cannot_post_output_tax()
    {
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequirePostableInvoice(
            "Draft", "Bill of supply", false, 118m, 100m, 9m, 9m, 0m, 0m));
        Assert.DoesNotThrow(() => M10Rules.RequirePostableInvoice(
            "Draft", "Bill of supply", false, 100m, 100m, 0m, 0m, 0m, 0m));
    }

    [Test]
    public void Posted_invoice_cancellation_requires_voucher_and_blocks_allocations_or_irn()
    {
        Assert.DoesNotThrow(() => M10Rules.RequireCancellablePostedInvoice("Posted", true, false, false));
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.RequireCancellablePostedInvoice("Draft", true, false, false));
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.RequireCancellablePostedInvoice("Posted", false, false, false));
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.RequireCancellablePostedInvoice("Posted", true, true, false));
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.RequireCancellablePostedInvoice("Posted", true, false, true));
    }

    [TestCase("Regular", "Tax invoice")]
    [TestCase("Composition", "Bill of supply")]
    [TestCase("Unspecified", "Unresolved")]
    public void Branch_registration_selects_invoice_type(string registration, string expected) =>
        Assert.That(M10Rules.InvoiceType(registration), Is.EqualTo(expected));

    [Test]
    public void Billing_mode_requires_customer_configuration_and_reason_for_a_real_override()
    {
        Assert.That(M10Rules.ResolveBillingMode("Monthly", null, null), Is.EqualTo("Monthly"));
        Assert.That(M10Rules.ResolveBillingMode("Monthly", "Monthly", null), Is.EqualTo("Monthly"));
        Assert.That(M10Rules.ResolveBillingMode("Monthly", "PerChallan", "Customer request"), Is.EqualTo("PerChallan"));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ResolveBillingMode(null, null, null));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ResolveBillingMode("Unknown", null, null));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ResolveBillingMode("Monthly", "PerChallan", null));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ResolveBillingMode("Monthly", "Unknown", "reason"));
    }

    [Test]
    public void Billing_modes_enforce_challan_date_and_order_grouping()
    {
        var orderA = Guid.NewGuid();
        var orderB = Guid.NewGuid();
        var sameDay = new[]
        {
            (orderA, new DateOnly(2026, 5, 14)),
            (orderB, new DateOnly(2026, 5, 14))
        };
        var sameOrder = new[]
        {
            (orderA, new DateOnly(2026, 5, 14)),
            (orderA, new DateOnly(2026, 5, 15))
        };

        Assert.DoesNotThrow(() => M10Rules.ValidateBillingGrouping("Daily", sameDay));
        Assert.DoesNotThrow(() => M10Rules.ValidateBillingGrouping("PerOrder", sameOrder));
        Assert.DoesNotThrow(() => M10Rules.ValidateBillingGrouping("Monthly", sameOrder));
        Assert.DoesNotThrow(() => M10Rules.ValidateBillingGrouping("PerChallan", sameOrder.Take(1).ToArray()));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ValidateBillingGrouping("PerChallan", sameOrder));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ValidateBillingGrouping("Daily", sameOrder));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ValidateBillingGrouping("PerOrder", sameDay));
        Assert.Throws<InvalidOperationException>(() => M10Rules.ValidateBillingGrouping("Monthly",
            new[] { (orderA, new DateOnly(2026, 5, 31)), (orderA, new DateOnly(2026, 6, 1)) }));
    }

    [Test]
    public void Charge_calculation_handles_gst_split_bill_of_supply_and_waiver_reason()
    {
        var intra = M10Rules.CalculateChargeAmounts(1000m, 18m, "CGST+SGST", "Tax invoice", false, null);
        Assert.That(intra, Is.EqualTo((1000m, 90m, 90m, 0m, 1180m)));

        var inter = M10Rules.CalculateChargeAmounts(1000m, 18m, "IGST", "Tax invoice", false, null);
        Assert.That(inter, Is.EqualTo((1000m, 0m, 0m, 180m, 1180m)));

        var bos = M10Rules.CalculateChargeAmounts(1000m, 18m, "CGST+SGST", "Bill of supply", false, null);
        Assert.That(bos, Is.EqualTo((1000m, 0m, 0m, 0m, 1000m)));

        var waived = M10Rules.CalculateChargeAmounts(1000m, 18m, "CGST+SGST", "Tax invoice", true, "Goodwill waiver");
        Assert.That(waived, Is.EqualTo((0m, 0m, 0m, 0m, 0m)));

        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.CalculateChargeAmounts(1000m, 18m, "CGST+SGST", "Tax invoice", true, ""));
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.CalculateChargeAmounts(-1m, 18m, "CGST+SGST", "Tax invoice", false, null));
    }

    [Test]
    public void Tcs_calculation_enforces_tenant_config_threshold_exemption_and_override()
    {
        var d = new DateOnly(2026, 6, 15);
        var disabled = M10Rules.CalculateTcs(false, 0m, 0m, true, d, null, null, 0m, 100000m, null, null);
        Assert.That(disabled.TcsAmount, Is.Zero);
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.CalculateTcs(false, 0m, 0m, true, d, null, null, 0m, 100000m, true, "force"));

        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.CalculateTcs(true, 0m, 0.1m, true, d, null, null, 0m, 100000m, null, null));

        // Crossing 50,00,000 threshold: prior 49,50,000 + current 1,00,000 => 50,000 taxable base @ 0.1% = 50.00
        var crossing = M10Rules.CalculateTcs(true, 5000000m, 0.1m, true, d, null, null, 4950000m, 100000m, null, null);
        Assert.That(crossing.TcsBase, Is.EqualTo(50000m));
        Assert.That(crossing.TcsAmount, Is.EqualTo(50m));
        Assert.That(crossing.Applied, Is.True);

        // Exempt customer
        var exempt = M10Rules.CalculateTcs(true, 5000000m, 0.1m, true, d, d.AddDays(10), "EX-01", 6000000m, 100000m, null, null);
        Assert.That(exempt.TcsAmount, Is.Zero);

        // Override requires reason
        Assert.Throws<InvalidOperationException>(() =>
            M10Rules.CalculateTcs(true, 5000000m, 0.1m, false, d, null, null, 6000000m, 100000m, true, ""));
        var overridden = M10Rules.CalculateTcs(true, 5000000m, 0.1m, false, d, null, null, 6000000m, 100000m, true, "CA confirmed");
        Assert.That(overridden.TcsAmount, Is.EqualTo(100m));
        Assert.That(overridden.Overridden, Is.True);
    }

    [Test]
    public void Irn_portal_cancellation_enforces_window_and_unblocks_invoice_cancellation()
    {
        var ackAt = new DateTimeOffset(2026, 6, 15, 10, 0, 0, TimeSpan.Zero);
        Assert.DoesNotThrow(() => M10Rules.RequireIrnCancellableOnPortal(
            "Posted", "IRN123", ackAt, null, 24, ackAt.AddHours(12), "Wrong quantity"));
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequireIrnCancellableOnPortal(
            "Posted", "IRN123", ackAt, null, 24, ackAt.AddHours(25), "Too late"));
        Assert.Throws<InvalidOperationException>(() => M10Rules.RequireIrnCancellableOnPortal(
            "Posted", "IRN123", ackAt, ackAt.AddHours(1), 24, ackAt.AddHours(2), "Already done"));

        Assert.DoesNotThrow(() => M10Rules.RequireCancellablePostedInvoice("Posted", true, false, true, true));
    }
}
