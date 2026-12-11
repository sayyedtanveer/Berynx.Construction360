using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.SalesOrders.Commands.Settings;

public sealed record UpdateDeliveryTolerancesCommand(M06ToleranceWrite Request);

public sealed class UpdateDeliveryTolerancesHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ISalesOrderWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(UpdateDeliveryTolerancesCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M06", "m06.orders.configure", ct);
        var r = command.Request;
        if (r.RmcPercent is < 0 or > 100 || r.SteelPercent is < 0 or > 100 ||
            decimal.Round(r.RmcPercent, 4) != r.RmcPercent ||
            decimal.Round(r.SteelPercent, 4) != r.SteelPercent)
            throw new ValidationException("Delivery tolerances must be between 0 and 100 with up to four decimals.");
        var subject = actor.ProviderSubject ?? actor.UserId.ToString();
        return await store.UpdateDeliveryTolerancesAsync(actor.UserId, tenant.TenantId, subject, r, ct);
    }
}
