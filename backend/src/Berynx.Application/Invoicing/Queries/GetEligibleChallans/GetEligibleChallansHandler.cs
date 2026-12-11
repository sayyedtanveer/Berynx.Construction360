using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.GetEligibleChallans;

public sealed record GetEligibleChallansQuery(Guid? BranchId);

public sealed class GetEligibleChallansHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetEligibleChallansQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.create", ct);
        var payload = await readStore.GetEligibleChallansAsync(query.BranchId, scopes, ct);
        return ApplicationResult.Ok(payload);
    }
}
