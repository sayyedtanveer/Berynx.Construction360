using Berynx.Api.Common;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Commands.Amendments;

namespace Berynx.Api.SalesOrders;

public static class SalesOrderAmendmentEndpoints
{
    public static void MapSalesOrderAmendmentEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/orders/{orderId:guid}/amendments", async (
            Guid orderId,
            M06AmendmentWrite request,
            ProposeSalesOrderAmendmentHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new ProposeSalesOrderAmendmentCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/amendments/{amendmentId:guid}/apply", async (
            Guid orderId,
            Guid amendmentId,
            M06ApplyAmendmentWrite request,
            ApplySalesOrderAmendmentHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new ApplySalesOrderAmendmentCommand(orderId, amendmentId, request), ct)).ToHttpResult());
    }
}
