using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.CancelInvoiceDraft;

public sealed record CancelInvoiceDraftCommand(Guid InvoiceId, M10InvoiceActionRequest Request);

public sealed class CancelInvoiceDraftHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelInvoiceDraftCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.create", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A cancellation reason is required.");
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.create", ct);
        return await store.CancelDraftAsync(actor.UserId, tenant.TenantId, command.InvoiceId, command.Request, scopes, ct);
    }
}
