using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.GetProformaPreview;

public sealed record GetProformaPreviewQuery(Guid[] ChallanIds, Guid? BranchId);

public sealed class GetProformaPreviewHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetProformaPreviewQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.view", ct);
        var payload = await readStore.GetProformaPreviewAsync(query.ChallanIds, query.BranchId, scopes, ct);
        return ApplicationResult.Ok(payload);
    }
}
