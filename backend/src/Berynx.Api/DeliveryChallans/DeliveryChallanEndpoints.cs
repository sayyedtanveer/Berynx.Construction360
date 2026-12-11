using Berynx.Api.Common;
using Berynx.Application.DeliveryChallans.Queries;

namespace Berynx.Api.DeliveryChallans;

public static class DeliveryChallanEndpoints
{
    public static void MapDeliveryChallanEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/challans", async (
            string? status, Guid? branchId, Guid? customerId, DateOnly? from, DateOnly? to,
            int? page, int? pageSize, ListChallansHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListChallansQuery(
                status, branchId, customerId, from, to, page, pageSize), ct)).ToHttpResult());

        api.MapGet("/challans/{challanId:guid}", async (
            Guid challanId, GetChallanByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetChallanByIdQuery(challanId), ct)).ToHttpResult());

        api.MapGet("/challans/{challanId:guid}/print", async (
            Guid challanId, PrintChallanHandler handler, CancellationToken ct) =>
        {
            var html = await handler.HandleAsync(new PrintChallanQuery(challanId), ct);
            return html is null ? Results.NotFound() : Results.Content(html, "text/html; charset=utf-8");
        });
    }
}
