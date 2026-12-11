using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.GetInvoiceById;

public sealed record GetInvoiceByIdQuery(Guid InvoiceId);

public sealed class GetInvoiceByIdHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetInvoiceByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.view", ct);
        var detail = await readStore.GetInvoiceDetailAsync(query.InvoiceId, ct);
        if (detail is null)
            return ApplicationResult.NotFound();
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == detail.BranchId))
            return ApplicationResult.Forbid();
        return ApplicationResult.Ok(detail.Payload);
    }
}
