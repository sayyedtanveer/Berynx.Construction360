using Berynx.Api.Common;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Commands.Schedules;

namespace Berynx.Api.SalesOrders;

public static class DeliveryScheduleEndpoints
{
    public static void MapDeliveryScheduleEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/orders/{orderId:guid}/schedules", async (
            Guid orderId,
            M06ScheduleWrite request,
            AddDeliverySchedulesHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new AddDeliverySchedulesCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/schedules/{scheduleId:guid}/apply", async (
            Guid orderId,
            Guid scheduleId,
            M06ApplyAmendmentWrite request,
            ApplyDeliveryScheduleHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new ApplyDeliveryScheduleCommand(orderId, scheduleId, request), ct)).ToHttpResult());
    }
}
