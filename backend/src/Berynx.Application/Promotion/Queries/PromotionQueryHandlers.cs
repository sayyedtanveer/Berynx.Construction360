using Berynx.Application.Tenancy;

namespace Berynx.Application.Promotion.Queries;

public sealed record ListCatalogueQuery;
public sealed record ListConsentsQuery(Guid? ContactId);
public sealed record GetPublicCatalogueQuery(Guid TenantId);
public sealed record ListCampaignsQuery(string? Status);
public sealed record GetCampaignDetailQuery(Guid CampaignId);
public sealed record ListTemplatesQuery(string? Status);

public sealed class PromotionQueryHandlers(
    ITenantModuleAccess access,
    IPromotionReadStore readStore)
{
    public async Task<IReadOnlyList<object>> Handle(ListCatalogueQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var viewScopes = await access.Scopes(actor.UserId, "m17.catalogue.view", ct);
        if (viewScopes.Any(scope => scope.ScopeType == "All"))
            await access.Require("M17", "m17.catalogue.view", ct);
        else
            await access.Require("M17", "m17.catalogue.manage", ct);
        return await readStore.ListCatalogueAsync(ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListConsentsQuery query, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M17", "m17.consent.view", ct);
        return await readStore.ListConsentsAsync(query.ContactId, ct);
    }

    public Task<object?> Handle(GetPublicCatalogueQuery query, CancellationToken ct)
        => readStore.GetPublicCatalogueAsync(query.TenantId, ct);

    public async Task<IReadOnlyList<object>> Handle(ListCampaignsQuery query, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await readStore.ListCampaignsAsync(query.Status, ct);
    }

    public async Task<object?> Handle(GetCampaignDetailQuery query, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await readStore.GetCampaignDetailAsync(query.CampaignId, ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListTemplatesQuery query, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await readStore.ListTemplatesAsync(query.Status, ct);
    }
}
