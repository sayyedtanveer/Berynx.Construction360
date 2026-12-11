using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.DeliveryChallans.Queries;

public sealed record ListChallansQuery(
    string? Status, Guid? BranchId, Guid? CustomerId, DateOnly? From, DateOnly? To, int? Page, int? PageSize);
public sealed record GetChallanByIdQuery(Guid ChallanId);
public sealed record PrintChallanQuery(Guid ChallanId);

public sealed class ListChallansHandler(ITenantModuleAccess access, IChallanReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListChallansQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M09", "m09.challans.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m09.challans.view", ct);
        var safePage = Math.Max(1, query.Page ?? 1);
        var safeSize = Math.Clamp(query.PageSize ?? 50, 1, 200);
        return ApplicationResult.Ok(await readStore.ListChallansAsync(
            query.Status, query.BranchId, query.CustomerId, query.From, query.To, safePage, safeSize, scopes, ct));
    }
}

public sealed class GetChallanByIdHandler(ITenantModuleAccess access, IChallanReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetChallanByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M09", "m09.challans.view", ct);
        var detail = await readStore.GetChallanDetailAsync(query.ChallanId, ct);
        if (detail is null) return ApplicationResult.NotFound();
        var scopes = await access.Scopes(actor.UserId, "m09.challans.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == detail.BranchId))
            throw new UnauthorizedAccessException("No access to this challan branch.");
        return ApplicationResult.Ok(detail.Payload);
    }
}

public sealed class PrintChallanHandler(ITenantModuleAccess access, IChallanReadStore readStore)
{
    public async Task<string?> HandleAsync(PrintChallanQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M09", "m09.challans.view", ct);
        var print = await readStore.GetChallanPrintAsync(query.ChallanId, ct);
        if (print is null) return null;
        var scopes = await access.Scopes(actor.UserId, "m09.challans.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == print.BranchId))
            throw new UnauthorizedAccessException("No access to this challan branch.");
        return print.Html;
    }
}
