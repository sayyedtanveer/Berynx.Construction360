using System.Security.Claims;
using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;
using Berynx.Application.Tenancy;

namespace Berynx.Api.IdentityAccess;

public static class ProfileSessionEndpoints
{
    public sealed record CodeRequest(string Code, string? CurrentCode);

    public static void MapProfileSessionEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/profile", async (GetProfileHandler handler, ClaimsPrincipal principal, CancellationToken ct) =>
        {
            var sessionId = Guid.TryParse(principal.FindFirstValue("sid"), out var parsed) ? parsed : Guid.Empty;
            return Results.Ok(await handler.Handle(new GetProfileQuery(sessionId), ct));
        });

        api.MapPut("/profile", async (ProfileWrite request, UpdateProfileHandler handler, CancellationToken ct) =>
            Results.Ok(await handler.Handle(new UpdateProfileCommand(request), ct)));

        api.MapPost("/mfa/setup", async (IM02Access access, M02AuthenticationService authentication,
            RecordMfaAuditHandler auditHandler, CancellationToken ct) =>
        {
            var user = await access.CurrentUser(ct);
            var identityUserId = user.IdentityUserId ?? throw new UnauthorizedAccessException();
            var setup = await authentication.BeginTotp(identityUserId, ct);
            await auditHandler.Handle(new RecordMfaAuditCommand(user, "MFA setup started"), ct);
            return Results.Ok(new { setup.ProvisioningUri, setup.ManualKey });
        });

        api.MapPost("/mfa/confirm", async (CodeRequest request, IM02Access access,
            M02AuthenticationService authentication, RecordMfaAuditHandler auditHandler, CancellationToken ct) =>
        {
            var user = await access.CurrentUser(ct);
            var identityUserId = user.IdentityUserId ?? throw new UnauthorizedAccessException();
            var recoveryCodes = await authentication.ConfirmTotp(
                identityUserId, request.Code, request.CurrentCode, ct);
            await auditHandler.Handle(new RecordMfaAuditCommand(user, "MFA enabled"), ct);
            return Results.Ok(new { recoveryCodes });
        });

        api.MapGet("/sessions", async (GetActiveSessionsHandler handler, IConfiguration configuration,
            ClaimsPrincipal principal, CancellationToken ct) =>
        {
            var sessionId = Guid.TryParse(principal.FindFirstValue("sid"), out var parsed) ? parsed : Guid.Empty;
            var idleMinutes = Math.Clamp(configuration.GetValue("Authentication:SessionIdleMinutes", 30), 5, 1440);
            return Results.Ok(await handler.Handle(new GetActiveSessionsQuery(sessionId, idleMinutes), ct));
        });

        api.MapDelete("/sessions/{sessionId:guid}", async (Guid sessionId, IM02Access access,
            M02AuthenticationService authentication, ICurrentTenantContext tenant, CancellationToken ct) =>
        {
            var user = await access.CurrentUser(ct);
            await authentication.RevokeSession(tenant.TenantId, sessionId, user.UserId, false, ct);
            return Results.NoContent();
        });

        api.MapPost("/logout", async (IM02Access access, M02AuthenticationService authentication,
            ICurrentTenantContext tenant, ClaimsPrincipal principal, HttpContext context, CancellationToken ct) =>
        {
            var user = await access.CurrentUser(ct);
            if (!Guid.TryParse(principal.FindFirstValue("sid"), out var sessionId))
                throw new UnauthorizedAccessException();
            await authentication.RevokeSession(tenant.TenantId, sessionId, user.UserId, false, ct);
            AuthEndpoints.ClearRefreshCookie(context);
            return Results.NoContent();
        });

        api.MapPost("/logout-all", async (IM02Access access, M02AuthenticationService authentication,
            ICurrentTenantContext tenant, HttpContext context, CancellationToken ct) =>
        {
            var user = await access.CurrentUser(ct);
            var identityUserId = user.IdentityUserId ?? throw new UnauthorizedAccessException();
            await authentication.RevokeSession(tenant.TenantId, identityUserId, identityUserId, true, ct);
            AuthEndpoints.ClearRefreshCookie(context);
            return Results.NoContent();
        });
    }
}
