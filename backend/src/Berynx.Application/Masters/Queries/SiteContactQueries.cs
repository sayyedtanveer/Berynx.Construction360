namespace Berynx.Application.Masters.Queries;

public sealed record ListSitesQuery(Guid? CustomerPartyId);
public sealed record ListContactsQuery(Guid? PartyId);

public sealed class SiteContactQueryHandlers(IMasterService masters, IMastersReadStore readStore)
{
    public async Task<object> Handle(ListSitesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        return await readStore.ListSites(query.CustomerPartyId, user, ct);
    }

    public async Task<object> Handle(ListContactsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListContacts(query.PartyId, ct);
    }
}
