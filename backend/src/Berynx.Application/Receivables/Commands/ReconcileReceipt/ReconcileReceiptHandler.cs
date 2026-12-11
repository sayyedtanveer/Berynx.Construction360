using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.ReconcileReceipt;

public sealed record ReconcileReceiptCommand(Guid ReceiptId, M11ReconcileReceiptRequest Request);

public sealed class ReconcileReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ReconcileReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.reconcile", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.reconcile", ct);
        return await store.ReconcileReceiptAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
