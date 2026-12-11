using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.RecordEInvoice;

public sealed record RecordEInvoiceCommand(Guid InvoiceId, M10RecordEInvoiceRequest Request);

public sealed class RecordEInvoiceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RecordEInvoiceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Irn) || command.Request.Irn.Trim().Length > 100 ||
            string.IsNullOrWhiteSpace(command.Request.AckNumber) || command.Request.AckNumber.Trim().Length > 64)
            throw new ValidationException("Valid IRN and acknowledgement number are required.");
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.post", ct);
        return await store.RecordEInvoiceAsync(actor.UserId, tenant.TenantId, command.InvoiceId, command.Request, scopes, ct);
    }
}
