using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Commands.BulkInvoiceRun;

public sealed record BulkInvoiceRunCommand(M10BulkInvoiceRunRequest Request);

public sealed class BulkInvoiceRunHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(BulkInvoiceRunCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.create", ct);
        return await store.RunBulkInvoiceAsync(actor.UserId, tenant.TenantId, command.Request, scopes, ct);
    }
}
