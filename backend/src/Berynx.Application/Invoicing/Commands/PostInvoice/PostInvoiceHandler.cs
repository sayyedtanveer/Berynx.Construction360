using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.PostInvoice;

public sealed record PostInvoiceCommand(Guid InvoiceId, M10InvoiceActionRequest Request);

public sealed class PostInvoiceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(PostInvoiceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A posting confirmation reason is required.");
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.post", ct);
        return await store.PostInvoiceAsync(actor.UserId, tenant.TenantId, command.InvoiceId, command.Request, scopes, ct);
    }
}
