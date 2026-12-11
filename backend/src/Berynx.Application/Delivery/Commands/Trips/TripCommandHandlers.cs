using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Delivery.Commands.Trips;

public sealed record RecordTripActionCommand(Guid TripId, M08TripActionWrite Request);

public sealed class RecordTripActionHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IDeliveryWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RecordTripActionCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.update", ct);
        if (string.IsNullOrWhiteSpace(command.Request.ActionId) || command.Request.ActionId.Length > 100)
            throw new ValidationException("A unique driver action ID is required.");
        if (command.Request.DeviceAt > DateTimeOffset.UtcNow.AddMinutes(5))
            throw new ValidationException("Device action time cannot be more than five minutes in the future.");
        return await store.RecordTripActionAsync(actor.UserId, tenant.TenantId, command.TripId, command.Request, ct);
    }
}
