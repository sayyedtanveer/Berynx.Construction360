using Berynx.Api.Common;
using Berynx.Application.Delivery;
using Berynx.Application.Delivery.Commands.Trips;

namespace Berynx.Api.Delivery;

public static class DeliveryTripEndpoints
{
    public static void MapDeliveryTripEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/trips/{tripId:guid}/actions", async (
            Guid tripId, M08TripActionWrite request, RecordTripActionHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RecordTripActionCommand(tripId, request), ct)).ToHttpResult());
    }
}
