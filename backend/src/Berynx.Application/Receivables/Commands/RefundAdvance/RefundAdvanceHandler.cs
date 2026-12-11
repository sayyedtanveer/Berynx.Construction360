using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.RefundAdvance;

public sealed record RefundAdvanceCommand(Guid ReceiptId, M11AdvanceRefundRequest Request);

public sealed class RefundAdvanceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(RefundAdvanceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.IdempotencyKey) || command.Request.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.RefundAdvanceAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
