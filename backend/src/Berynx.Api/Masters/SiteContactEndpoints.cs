using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class SiteContactEndpoints
{
    public static void MapSiteContactEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/sites", async (Guid? customerPartyId,
            SiteContactQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListSitesQuery(customerPartyId), ct)));

        api.MapPost("/sites", async (SiteWrite request,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateSiteCommand(request), ct)).ToHttpResult());

        api.MapPut("/sites/{siteId:guid}", async (Guid siteId, SiteWrite request,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateSiteCommand(siteId, request), ct)));

        api.MapPost("/sites/{siteId:guid}/deactivate", async (Guid siteId, long version,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateSiteCommand(siteId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/contacts", async (Guid? partyId,
            SiteContactQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListContactsQuery(partyId), ct)));

        api.MapPost("/contacts", async (ContactWrite request,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateContactCommand(request), ct)).ToHttpResult());

        api.MapPut("/contacts/{contactId:guid}", async (Guid contactId, ContactWrite request,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateContactCommand(contactId, request), ct)));

        api.MapPost("/contacts/{contactId:guid}/deactivate", async (Guid contactId, long version,
            SiteContactCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateContactCommand(contactId, version), ct);
            return Results.NoContent();
        });
    }
}
