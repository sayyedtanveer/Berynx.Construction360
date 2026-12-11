using Berynx.Api.Masters;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.SalesOrders;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.Masters;

public sealed class Customer360Tests
{
    [TestCase(3, 2, "33.33")]
    [TestCase(2, 3, "0")]
    [TestCase(0, 0, "0")]
    public void RemainingOrderValueUsesOnlyUndeliveredQuantity(int ordered, int delivered, string expected)
    {
        var line = new M06SalesOrderLine { OrderedQuantity = ordered, DeliveredQuantity = delivered, Total = 100m };
        Assert.That(line.PendingValue(), Is.EqualTo(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Test]
    public async Task RestrictedCreditSourcesCannotProduceTenantWideTotals()
    {
        var access = new Mock<ITenantModuleAccess>();
        access.Setup(x => x.CurrentUser(default)).ReturnsAsync(new M02User { UserId = Guid.NewGuid() });
        var provider = new M03CreditFactsProvider(null!, access.Object);
        var facts = await provider.GetFacts(Guid.NewGuid(), default);
        Assert.Multiple(() => {
            Assert.That(facts.Available, Is.False);
            Assert.That(facts.Outstanding, Is.Null);
            Assert.That(facts.UndeliveredConfirmedOrders, Is.Null);
        });
    }
}
