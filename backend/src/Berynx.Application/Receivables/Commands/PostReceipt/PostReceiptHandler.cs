using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.PostReceipt;

public sealed record PostReceiptCommand(Guid ReceiptId, M11ReceiptPostRequest Request);

public sealed class PostReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(PostReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason))
            throw new ValidationException("A posting confirmation reason is required.");
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.PostReceiptAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
