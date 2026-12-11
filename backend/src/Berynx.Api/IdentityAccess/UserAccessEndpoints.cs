using Berynx.Api.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Api.IdentityAccess;

public static class UserAccessEndpoints
{
    public static void MapUserAccessEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/security-policy", async (GetSecurityPolicyHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetSecurityPolicyQuery(), ct)));

        api.MapPut("/security-policy", async (SecurityPolicyWrite request,
            UpdateSecurityPolicyHandler handler, CancellationToken ct) =>
            (await handler.Handle(new UpdateSecurityPolicyCommand(request), ct)).ToHttpResult());

        api.MapGet("/users", async (GetUsersHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetUsersQuery(), ct)));

        api.MapGet("/scopes", async (GetScopesHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetScopesQuery(), ct)));

        api.MapGet("/context", async (GetUserContextHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetUserContextQuery(), ct)));

        api.MapGet("/users/{id:guid}/effective-access", async (Guid id, ITenantModuleAccess access,
            ICurrentTenantContext tenant, BerynxDbContext db, IIdentityAccessReadStore readStore, CancellationToken ct) =>
        {
            await access.Require("M02", "users.view", ct);
            var actor = await access.CurrentUser(ct);
            var scopes = await access.Scopes(actor.UserId, "users.view", ct);
            if (!scopes.Any(scope => scope.ScopeType == "All")) return Results.Forbid();
            var user = await db.Set<M02User>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.TenantId == tenant.TenantId && x.UserId == id && x.Status == "Active", ct);
            return user is null ? Results.NotFound() : Results.Ok(await readStore.GetUserContext(tenant.TenantId, user, ct));
        });

        api.MapPost("/users", async (InviteRequest request, InviteUserHandler handler, CancellationToken ct) =>
        {
            var result = await handler.Handle(new InviteUserCommand(request), ct);
            return Results.Created($"/api/v1/m02/users/{result.UserId}", result);
        });

        api.MapPost("/users/{id:guid}/resend", async (Guid id, ResendInvitationHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new ResendInvitationCommand(id), ct);
            return Results.NoContent();
        });

        api.MapPut("/users/{id:guid}/roles", async (Guid id, UserRolesRequest request,
            UpdateUserRolesHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new UpdateUserRolesCommand(id, request), ct)));

        api.MapPost("/users/{id:guid}/revoke-invitation", async (Guid id,
            RevokeInvitationHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new RevokeInvitationCommand(id), ct);
            return Results.NoContent();
        });

        api.MapGet("/users/{id:guid}/open-tasks", async (Guid id,
            GetUserOpenTasksHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new GetUserOpenTasksQuery(id), ct)));

        api.MapPost("/users/{id:guid}/deactivate", async (Guid id, UserDeactivationRequest request,
            DeactivateUserHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new DeactivateUserCommand(id, request), ct);
            return Results.NoContent();
        });

        api.MapPost("/users/{id:guid}/activate", async (Guid id,
            ActivateUserHandler handler, CancellationToken ct) =>
        {
            await handler.Handle(new ActivateUserCommand(id), ct);
            return Results.NoContent();
        });
    }
}
