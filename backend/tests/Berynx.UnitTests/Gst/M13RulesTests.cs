using Berynx.Domain.Gst;
using Berynx.Domain.Gst.Policies;
using NUnit.Framework;

namespace Berynx.UnitTests.Gst;

[TestFixture]
public sealed class M13RulesTests
{
    [Test]
    public void Filing_requires_first_day_and_uses_actual_month_end() =>
        Assert.That(M13Rules.MonthEnd(new DateOnly(2026, 2, 1)), Is.EqualTo(new DateOnly(2026, 2, 28)));

    [Test]
    public void Filing_is_blocked_when_export_errors_remain() =>
        Assert.Throws<InvalidOperationException>(() => M13Rules.RequireReadyToFile(1));

    [Test]
    public void Workspace_filing_and_export_check_the_same_recorded_invoice_fields()
    {
        Assert.That(GstFilingPolicy.InvoiceErrors("", "", "", "Required", null), Is.EqualTo(new[]
        {
            "Missing customer GSTIN", "Missing place of supply", "Invoice number invalid", "Required IRN missing"
        }));
        Assert.That(GstFilingPolicy.InvoiceErrors("INV-001", "27AAPFU0939F1ZV", "27", "Not prepared", null), Is.Empty);
        Assert.That(GstFilingPolicy.InvoiceErrors("INV-001", "27AAPFU0939F1ZX", "27", "Not prepared", null),
            Is.EqualTo(new[] { "Invalid customer GSTIN" }));
    }

    [Test]
    public void Readiness_is_bounded_to_zero_through_one_hundred()
    {
        Assert.That(M13Rules.ReadinessPercent(4, 3), Is.EqualTo(75));
        Assert.That(M13Rules.ReadinessPercent(0, 0), Is.EqualTo(100));
    }
}
