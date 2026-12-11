using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Commands.Amendments;

public sealed record ProposeSalesOrderAmendmentCommand(Guid OrderId, M06AmendmentWrite Request);
public sealed record ApplySalesOrderAmendmentCommand(Guid OrderId, Guid AmendmentId, M06ApplyAmendmentWrite Request);

public sealed class ProposeSalesOrderAmendmentHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ProposeSalesOrderAmendmentCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.amend", ct);
        return await store.ProposeAmendmentAsync(actor.UserId, tenant.TenantId, command.OrderId, command.Request, ct);
    }
}

public sealed class ApplySalesOrderAmendmentHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ApplySalesOrderAmendmentCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.amend", ct);
        return await store.ApplyAmendmentAsync(actor.UserId, tenant.TenantId, command.OrderId, command.AmendmentId, command.Request, ct);
    }
}
