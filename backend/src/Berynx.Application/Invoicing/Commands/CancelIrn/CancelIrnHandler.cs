using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Commands.CancelIrn;

public sealed record CancelIrnCommand(Guid InvoiceId, M10CancelIrnRequest Request);

public sealed class CancelIrnHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelIrnCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.post", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.post", ct);
        return await store.CancelIrnAsync(actor.UserId, tenant.TenantId, command.InvoiceId, command.Request, scopes, ct);
    }
}
