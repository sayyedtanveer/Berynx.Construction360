using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.ListInvoices;

public sealed record ListInvoicesQuery(string? Status, Guid? BranchId, int? Page, int? PageSize);

public sealed class ListInvoicesHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListInvoicesQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.view", ct);
        var safePage = Math.Max(1, query.Page ?? 1);
        var safeSize = Math.Clamp(query.PageSize ?? 50, 1, 200);
        var payload = await readStore.ListInvoicesAsync(query.Status, query.BranchId, safePage, safeSize, scopes, ct);
        return ApplicationResult.Ok(payload);
    }
}
