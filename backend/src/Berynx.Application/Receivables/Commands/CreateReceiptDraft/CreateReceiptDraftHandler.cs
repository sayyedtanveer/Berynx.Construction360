using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.CreateReceiptDraft;

public sealed record CreateReceiptDraftCommand(M11ReceiptDraftRequest Request);

public sealed class CreateReceiptDraftHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    private static readonly string[] PaymentMethods =
        ["Cash", "Bank transfer", "UPI", "Cheque", "Post-dated cheque", "Adjustment"];

    public async Task<ApplicationResult> HandleAsync(CreateReceiptDraftCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.create", ct);
        var r = command.Request;
        if (string.IsNullOrWhiteSpace(r.IdempotencyKey) || r.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
        if (r.Allocations is null || r.Allocations.Any(x => x.Amount <= 0))
            throw new ValidationException("Receipt allocations must be positive.");
        if (r.Allocations.Select(x => x.InvoiceId).Distinct().Count() != r.Allocations.Length)
            throw new ValidationException("Each invoice may appear only once in a receipt allocation.");
        if (!PaymentMethods.Contains(r.PaymentMethod, StringComparer.Ordinal))
            throw new ValidationException("Select a supported payment method.");
        if (r.Amount <= 0 || r.TdsAmount < 0 || r.BankCharges < 0 || r.TdsAmount + r.BankCharges > r.Amount)
            throw new ValidationException("Receipt, TDS and bank-charge amounts are invalid.");

        var scopes = await access.Scopes(actor.UserId, "m11.receipts.create", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == r.BranchId))
            return ApplicationResult.Forbid();

        return await store.CreateReceiptDraftAsync(actor.UserId, tenant.TenantId, r, scopes, ct);
    }
}
