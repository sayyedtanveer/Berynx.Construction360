using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.CancelReceipt;

public sealed record CancelReceiptCommand(Guid ReceiptId, M11ReceiptCancelRequest Request);

public sealed class CancelReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CancelReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.CancelReceiptAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
