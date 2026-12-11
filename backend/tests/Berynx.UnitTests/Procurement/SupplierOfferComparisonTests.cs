using Berynx.Domain.Procurement.Policies;
using NUnit.Framework;

namespace Berynx.UnitTests.Procurement;

public sealed class SupplierOfferComparisonTests
{
    [Test]
    public void Normalizes_purchase_pack_rates_and_checks_recorded_service_areas()
    {
        Assert.That(SupplierOfferComparison.ToBaseRate(750, 25), Is.EqualTo(30m));
        Assert.That(SupplierOfferComparison.CoversArea("Pune; 27", "Mumbai", "27"), Is.True);
        Assert.That(SupplierOfferComparison.CoversArea("Pune", null, null), Is.False);
        Assert.That(SupplierOfferComparison.CoversArea("Pune", "Pune Rural", "27"), Is.False);
    }
    [Test]
    public void Landed_cost_excludes_only_confirmed_recoverable_tax()
    {
        var cost = SupplierOfferComparison.Calculate(10, 100, 20, 100, 10, 5, 0, 5, 180, 150);
        Assert.That(cost!.Landed, Is.EqualTo(1130m));
        Assert.That(cost.PerPurchaseUnit, Is.EqualTo(113m));
    }

    [Test]
    public void Missing_freight_prevents_a_comparable_total()
    {
        Assert.That(SupplierOfferComparison.Calculate(10, 100, 0, null, 0, 0, 0, 0, 180, 0), Is.Null);
    }
}
