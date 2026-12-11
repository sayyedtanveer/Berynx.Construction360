using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Queries;

public sealed class GetOrderOverviewHandler(
    ITenantModuleAccess access, ISalesOrderReadStore orders, IOrderOverviewReadStore overview)
{
    public async Task<ApplicationResult> HandleAsync(Guid orderId, bool includeDelivery, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.view", ct);
        var scope = await orders.GetOrderScopeContextAsync(orderId, ct);
        if (scope is null || !await GetSalesOrderByIdHandler.InViewScope(access, actor.UserId, scope, ct))
            return ApplicationResult.NotFound();

        var result = await overview.ReadAsync(orderId, actor.UserId, includeDelivery, ct);
        return result is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(result);
    }
}
