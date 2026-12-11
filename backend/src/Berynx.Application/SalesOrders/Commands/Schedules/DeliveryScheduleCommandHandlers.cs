using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Commands.Schedules;

public sealed record AddDeliverySchedulesCommand(Guid OrderId, M06ScheduleWrite Request);
public sealed record ApplyDeliveryScheduleCommand(Guid OrderId, Guid ScheduleId, M06ApplyAmendmentWrite Request);

public sealed class AddDeliverySchedulesHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(AddDeliverySchedulesCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.schedule", ct);
        return await store.AddSchedulesAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class ApplyDeliveryScheduleHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ApplyDeliveryScheduleCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.schedule", ct);
        return await store.ApplyScheduleAsync(actor.UserId, tenant.TenantId, command.OrderId, command.ScheduleId, command.Request, ct);
    }
}
