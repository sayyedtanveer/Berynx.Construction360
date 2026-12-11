using Berynx.Application.Common;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Queries;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Invoicing;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Moq;
using NUnit.Framework;

namespace Berynx.UnitTests.SalesOrders;

public sealed class OrderOverviewTests
{
    [Test]
    public async Task Overview_hides_an_order_outside_the_view_scope()
    {
        var actor = new M02User { UserId = Guid.NewGuid() };
        var orderId = Guid.NewGuid();
        var branch = Guid.NewGuid();
        var access = new Mock<ITenantModuleAccess>();
        var orders = new Mock<ISalesOrderReadStore>();
        var overview = new Mock<IOrderOverviewReadStore>(MockBehavior.Strict);
        access.Setup(x => x.CurrentUser(default)).ReturnsAsync(actor);
        orders.Setup(x => x.GetOrderScopeContextAsync(orderId, default))
            .ReturnsAsync(new SalesOrderScopeContext(branch, Guid.NewGuid(), []));
        var handler = new GetOrderOverviewHandler(access.Object, orders.Object, overview.Object);

        var result = await handler.HandleAsync(orderId, true, default);

        Assert.That(result.Kind, Is.EqualTo(ApplicationResultKind.NotFound));
        access.Verify(x => x.Require("M06", "m06.orders.view", default), Times.Once);
        overview.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Overview_reuses_order_plant_scope_and_passes_the_flag_to_the_read_model()
    {
        var actor = new M02User { UserId = Guid.NewGuid() };
        var orderId = Guid.NewGuid();
        var plant = Guid.NewGuid();
        var access = new Mock<ITenantModuleAccess>();
        var orders = new Mock<ISalesOrderReadStore>();
        var overview = new Mock<IOrderOverviewReadStore>();
        var projection = new OrderOverview([new("receipts", "notStarted", [])], [], null, null);
        access.Setup(x => x.CurrentUser(default)).ReturnsAsync(actor);
        access.Setup(x => x.Scopes(actor.UserId, "m06.orders.view", default)).ReturnsAsync([("Plant", plant)]);
        orders.Setup(x => x.GetOrderScopeContextAsync(orderId, default))
            .ReturnsAsync(new SalesOrderScopeContext(Guid.NewGuid(), Guid.NewGuid(), [plant]));
        overview.Setup(x => x.ReadAsync(orderId, actor.UserId, false, default)).ReturnsAsync(projection);

        var result = await new GetOrderOverviewHandler(access.Object, orders.Object, overview.Object)
            .HandleAsync(orderId, false, default);

        Assert.That(result.Payload, Is.SameAs(projection));
        overview.Verify(x => x.ReadAsync(orderId, actor.UserId, false, default), Times.Once);
    }

    [Test]
    public void Reconciliation_distinguishes_undispatched_from_dispatched_without_verified_acceptance()
    {
        Assert.Multiple(() =>
        {
            Assert.That(DeliveryReconciliationQuantities.NotDispatched(100m, 96m), Is.EqualTo(4m));
            Assert.That(DeliveryReconciliationQuantities.DispatchedNotAccepted(96m, 94.5m), Is.EqualTo(1.5m));
            Assert.That(DeliveryReconciliationQuantities.DispatchedNotAccepted(96m, null), Is.Null);
            Assert.That(DeliveryReconciliationQuantities.NotDispatched(100m, null), Is.Null);
            Assert.That(DeliveryReconciliationQuantities.AboveOrdered(100m, 101.25m), Is.EqualTo(1.25m));
        });
    }

    [Test]
    public void Billing_candidates_translate_the_verified_trip_and_reservation_predicates_offline()
    {
        var tenant = new Mock<ICurrentTenantContext>();
        tenant.SetupGet(x => x.TenantId).Returns(Guid.NewGuid());
        var options = new DbContextOptionsBuilder<BerynxDbContext>().UseNpgsql(
            "Host=127.0.0.1;Port=1;Database=translation_only;Username=unused;Password=unused").Options;
        using var db = new BerynxDbContext(options, tenant.Object);

        var sql = BillableChallansQuery.Eligible(db).ToQueryString();

        Assert.That(sql, Does.Contain("ReceiverVerifiedByUserId").And.Contain("Verified")
            .And.Contain("BranchId").And.Contain("TenantId").And.Contain("ReleasedAt").And.Contain("NOT EXISTS"));
    }
}
