using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Receivables.Commands.ChequeAction;

public sealed record ChequeActionCommand(Guid ReceiptId, M11ChequeActionRequest Request);

public sealed class ChequeActionHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReceivablesWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ChequeActionCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M11", "m11.receipts.post", ct);
        var scopes = await access.Scopes(actor.UserId, "m11.receipts.post", ct);
        return await store.ChequeActionAsync(actor.UserId, tenant.TenantId, command.ReceiptId, command.Request, scopes, ct);
    }
}
