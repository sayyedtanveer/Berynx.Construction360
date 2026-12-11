using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.CreateInvoiceDraft;

public sealed record CreateInvoiceDraftCommand(M10CreateDraftRequest Request);

public static class CreateInvoiceDraftValidator
{
    public static void Validate(M10CreateDraftRequest request)
    {
        if (request.ChallanIds is null || request.ChallanIds.Length == 0 || request.ChallanIds.Length > 200)
            throw new ValidationException("Select between one and 200 delivery challans.");
        if (request.ChallanIds.Distinct().Count() != request.ChallanIds.Length)
            throw new ValidationException("The selected challan list contains duplicates.");
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
    }
}

public sealed class CreateInvoiceDraftHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateInvoiceDraftCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.create", ct);
        CreateInvoiceDraftValidator.Validate(command.Request);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.create", ct);
        return await store.CreateDraftAsync(actor.UserId, tenant.TenantId, command.Request, scopes, ct);
    }
}
