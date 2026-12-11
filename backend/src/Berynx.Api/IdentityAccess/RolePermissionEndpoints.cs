using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;

namespace Berynx.Api.IdentityAccess;

public static class RolePermissionEndpoints
{
    public static void MapRolePermissionEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/roles", async (GetRolesHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetRolesQuery(), ct)));

        api.MapPost("/roles", async (RoleWrite request, CreateRoleHandler handler, CancellationToken ct) =>
        {
            var result = await handler.Handle(new CreateRoleCommand(request), ct);
            return Results.Created($"/api/v1/m02/roles/{result.RoleId}", result);
        });

        api.MapPost("/roles/{id:guid}/clone", async (Guid id, RoleWrite request,
            CloneRoleHandler handler, CancellationToken ct) =>
        {
            var result = await handler.Handle(new CloneRoleCommand(id, request), ct);
            return Results.Created($"/api/v1/m02/roles/{result.RoleId}", result);
        });

        api.MapPut("/roles/{id:guid}", async (Guid id, RoleWrite request,
            UpdateRoleHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new UpdateRoleCommand(id, request), ct)));

        api.MapDelete("/roles/{id:guid}", async (Guid id, long version,
            DeleteRoleHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new DeleteRoleCommand(id, version), ct);
            return Results.NoContent();
        });
    }
}
