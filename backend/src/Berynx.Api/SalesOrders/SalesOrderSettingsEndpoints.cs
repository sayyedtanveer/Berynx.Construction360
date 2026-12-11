using Berynx.Api.Common;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Commands.Settings;
using Berynx.Application.SalesOrders.Queries;

namespace Berynx.Api.SalesOrders;

public static class SalesOrderSettingsEndpoints
{
    public static void MapSalesOrderSettingsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/settings/delivery-tolerances", async (
            GetDeliveryTolerancesHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new GetDeliveryTolerancesQuery(), ct)).ToHttpResult());

        api.MapPut("/settings/delivery-tolerances", async (
            M06ToleranceWrite request,
            UpdateDeliveryTolerancesHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new UpdateDeliveryTolerancesCommand(request), ct)).ToHttpResult());
    }
}
