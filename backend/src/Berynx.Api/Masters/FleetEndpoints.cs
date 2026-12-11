using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class FleetEndpoints
{
    public static void MapFleetEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/vehicles", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListVehiclesQuery(includeInactive), ct)));

        api.MapPost("/vehicles", async (VehicleWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateVehicleCommand(request), ct)).ToHttpResult());

        api.MapPut("/vehicles/{vehicleId:guid}", async (Guid vehicleId, VehicleWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateVehicleCommand(vehicleId, request), ct)));

        api.MapPost("/vehicles/{vehicleId:guid}/deactivate", async (Guid vehicleId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateVehicleCommand(vehicleId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/drivers", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListDriversQuery(includeInactive), ct)));

        api.MapPost("/drivers", async (DriverWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateDriverCommand(request), ct)).ToHttpResult());

        api.MapPut("/drivers/{driverId:guid}", async (Guid driverId, DriverWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateDriverCommand(driverId, request), ct)));

        api.MapPost("/drivers/{driverId:guid}/deactivate", async (Guid driverId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateDriverCommand(driverId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/equipment", async (bool includeInactive,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListEquipmentQuery(includeInactive), ct)));

        api.MapPost("/equipment", async (EquipmentWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateEquipmentCommand(request), ct)).ToHttpResult());

        api.MapPut("/equipment/{equipmentId:guid}", async (Guid equipmentId, EquipmentWrite request,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateEquipmentCommand(equipmentId, request), ct)));

        api.MapPost("/equipment/{equipmentId:guid}/deactivate", async (Guid equipmentId, long version,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateEquipmentCommand(equipmentId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/fleet/expiries", async (int? days,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetFleetExpiriesQuery(days), ct)));

        api.MapGet("/fleet/vehicles/{vehicleId:guid}/dispatch-eligibility", async (Guid vehicleId,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new CheckDispatchEligibilityQuery(vehicleId), ct)));

        api.MapGet("/fleet/drivers/{driverId:guid}/eligibility", async (Guid driverId,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new CheckDriverEligibilityQuery(driverId), ct)));

        api.MapGet("/fleet/equipment/{equipmentId:guid}/eligibility", async (Guid equipmentId,
            FleetCommercialQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new CheckEquipmentEligibilityQuery(equipmentId), ct)));

        api.MapPost("/fleet/vehicles/{vehicleId:guid}/expiry-override", async (Guid vehicleId,
            CreditOverrideWrite request, FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new RequestFleetOverrideCommand(vehicleId, request), ct)).ToHttpResult());

        api.MapPost("/fleet/expiry-notifications/refresh", async (int? days,
            FleetCommercialImportCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new RefreshFleetExpiryNotificationsCommand(days), ct)));
    }
}
