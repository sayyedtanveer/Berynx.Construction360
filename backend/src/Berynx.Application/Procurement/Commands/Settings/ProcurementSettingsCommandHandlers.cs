using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Procurement.Commands.Settings;

public sealed record UpdateReceiptTolerancesCommand(M07ReceiptToleranceWrite Request);

public sealed class UpdateReceiptTolerancesHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(UpdateReceiptTolerancesCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.goods_receipts.configure", ct);
        var r = command.Request;
        if (r.SteelPercent is < 0 or > 100 || r.CementPercent is < 0 or > 100 ||
            decimal.Round(r.SteelPercent, 4) != r.SteelPercent ||
            decimal.Round(r.CementPercent, 4) != r.CementPercent)
            throw new ValidationException("Receipt tolerances must be between 0 and 100 with up to four decimals.");
        var subject = actor.ProviderSubject ?? actor.UserId.ToString();
        return await store.UpdateReceiptTolerancesAsync(actor.UserId, tenant.TenantId, subject, r, ct);
    }
}
