using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;

namespace Berynx.Api.IdentityAccess;

public static class DelegationAuditEndpoints
{
    public static void MapDelegationAuditEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/delegations", async (GetDelegationsHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetDelegationsQuery(), ct)));

        api.MapPost("/delegations", async (DelegationRequest request,
            CreateDelegationHandler handler, CancellationToken ct) =>
        {
            var delegation = await handler.Handle(new CreateDelegationCommand(request), ct);
            return Results.Created($"/api/v1/m02/delegations/{delegation.DelegationId}", delegation);
        });

        api.MapDelete("/delegations/{id:guid}", async (Guid id,
            RevokeDelegationHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new RevokeDelegationCommand(id), ct);
            return Results.NoContent();
        });

        api.MapGet("/audit", async (GetAuditEventsHandler handler, Guid? userId, string? entity,
            string? action, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetAuditEventsQuery(userId, entity, action, from, to), ct)));

        api.MapGet("/audit/export", async (ExportAuditEventsHandler handler, Guid? userId,
            string? entity, string? action, DateTimeOffset? from, DateTimeOffset? to, CancellationToken ct) =>
        {
            var bytes = await handler.Handle(new ExportAuditEventsQuery(userId, entity, action, from, to), ct);
            return Results.File(bytes, "text/csv", "m02-audit.csv");
        });
    }
}
