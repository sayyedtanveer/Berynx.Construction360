using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.GetBulkInvoiceCandidates;

public sealed record GetBulkInvoiceCandidatesQuery(Guid BranchId, DateOnly InvoiceDate);

public sealed class GetBulkInvoiceCandidatesHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetBulkInvoiceCandidatesQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.create", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.create", ct);
        var payload = await readStore.GetBulkInvoiceCandidatesAsync(query.BranchId, query.InvoiceDate, scopes, ct);
        return ApplicationResult.Ok(payload);
    }
}
