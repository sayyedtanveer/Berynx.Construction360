using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.WriteOff;

public sealed record WriteOffReceiptCommand(Guid ReceiptId, M11WriteOffRequest Request);

public sealed class WriteOffReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(WriteOffReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.writeoff", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.writeoff", ct);
        return await store.WriteOffReceiptAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
