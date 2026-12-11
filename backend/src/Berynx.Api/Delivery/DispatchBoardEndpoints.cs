using Berynx.Api.Common;
using Berynx.Application.Delivery.Queries;

namespace Berynx.Api.Delivery;

public static class DispatchBoardEndpoints
{
    public static void MapDispatchBoardEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/dispatch-board", async (
            DateOnly? date, Guid? plantId, Guid? branchId,
            GetDispatchBoardHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetDispatchBoardQuery(date, plantId, branchId), ct)).ToHttpResult());
    }
}
