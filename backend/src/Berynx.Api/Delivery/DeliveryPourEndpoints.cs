using Berynx.Api.Common;
using Berynx.Application.Delivery;
using Berynx.Application.Delivery.Commands.Pours;
using Berynx.Application.Delivery.Queries;
using Berynx.Application.Tenancy;

namespace Berynx.Api.Delivery;

public static class DeliveryPourEndpoints
{
    public static void MapDeliveryPourEndpoints(this RouteGroupBuilder api)
    {
        api.MapPost("/pours", async (
            M08PourWrite request, CreatePourHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreatePourCommand(request), ct)).ToHttpResult());

        api.MapGet("/pours/{pourId:guid}", async (
            Guid pourId, GetPourByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPourByIdQuery(pourId), ct)).ToHttpResult());

        api.MapPost("/pours/{pourId:guid}/trips", async (
            Guid pourId, M08TripPlanWrite request, PlanTripsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PlanTripsCommand(pourId, request), ct)).ToHttpResult());

        api.MapGet("/pours/{pourId:guid}/supplier-commitments", async (Guid pourId, ITenantModuleAccess access,
            ISupplierTransportOptions store, CancellationToken ct) =>
        {
            await access.Require("M08", "m08.trips.supplier_transport", ct);
            return (await store.ListSupplierTransportOptions((await access.CurrentUser(ct)).UserId, pourId, ct)).ToHttpResult();
        });
    }
}
