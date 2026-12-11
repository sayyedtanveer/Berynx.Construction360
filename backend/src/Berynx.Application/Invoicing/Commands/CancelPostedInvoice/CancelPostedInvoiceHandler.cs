using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.CancelPostedInvoice;

public sealed record CancelPostedInvoiceCommand(Guid InvoiceId, M10InvoiceActionRequest Request);

public sealed class CancelPostedInvoiceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelPostedInvoiceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("A cancellation reason of 1–1000 characters is required.");
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.post", ct);
        return await store.CancelPostedInvoiceAsync(actor.UserId, tenant.TenantId, command.InvoiceId, command.Request, scopes, ct);
    }
}
