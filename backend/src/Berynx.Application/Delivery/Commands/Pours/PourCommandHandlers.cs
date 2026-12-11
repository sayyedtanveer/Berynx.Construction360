using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Delivery.Commands.Pours;

public sealed record CreatePourCommand(M08PourWrite Request);
public sealed record PlanTripsCommand(Guid PourId, M08TripPlanWrite Request);

public sealed class CreatePourHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IDeliveryWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreatePourCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.pours.schedule", ct);
        ValidatePour(command.Request);
        var subject = actor.ProviderSubject ?? actor.UserId.ToString();
        return await store.CreatePourAsync(actor.UserId, tenant.TenantId, subject, command.Request, ct);
    }

    private static void ValidatePour(M08PourWrite request)
    {
        if (request.ScheduleId == Guid.Empty || request.WindowEnd <= request.WindowStart ||
            request.PlacementMethod is not ("Pump" or "Boom" or "Crane" or "Direct") ||
            request.PumpQuantity < 0 || request.PumpQuantity > 10000 ||
            request.Slump?.Length > 40 || request.PumpType?.Length > 80 ||
            request.CustomerEngineer?.Length > 120 || request.Coordinator?.Length > 120 ||
            request.SpecialInstructions?.Length > 2000)
            throw new ValidationException("Pour schedule window, placement or details are invalid.");
    }
}

public sealed class PlanTripsHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IDeliveryWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(PlanTripsCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.plan", ct);
        if (command.Request.Trips is null || command.Request.Trips.Length is 0 or > 100 ||
            command.Request.Trips.Any(x => x.PlannedQuantity <= 0 || decimal.Round(x.PlannedQuantity, 3) != x.PlannedQuantity))
            throw new ValidationException("Plan 1–100 trips with positive quantities to three decimals.");
        return await store.PlanTripsAsync(actor.UserId, tenant.TenantId, command.PourId, command.Request, ct);
    }
}
