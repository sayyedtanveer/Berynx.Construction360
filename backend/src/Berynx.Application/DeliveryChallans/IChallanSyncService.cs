using Berynx.Domain.Delivery;
using Berynx.Domain.SalesOrders;

namespace Berynx.Application.DeliveryChallans;

public interface IChallanSyncService
{
    Task CreateFromCompletedTripAsync(
        Guid tenantId, Guid actorUserId, M08Trip trip, M08Pour pour,
        M06SalesOrder order, M06SalesOrderLine line, CancellationToken ct);

    Task<bool> SyncReceiverVerificationAsync(
        Guid tenantId, Guid actorUserId, M08Trip trip, string eventType, CancellationToken ct);
}
