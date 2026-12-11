using System.Security.Claims;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Onboarding;

namespace Berynx.Api.Onboarding;

public static class AuthSessionEndpoints
{
    public static void MapAuthSessionEndpoints(this WebApplication app)
    {
        app.MapGet("/api/v1/auth/session", async (ClaimsPrincipal p, IM02Access access, CancellationToken ct) =>
        {
            if (p.IsInRole("PlatformAdmin"))
                return Results.Ok(new { authenticated = true, platform = true, admin = false, accounts = false });
            var user = await access.CurrentUser(ct);
            return Results.Ok(new
            {
                authenticated = true,
                platform = false,
                admin = await access.HasPermission(user.UserId, "users.edit", ct),
                accounts = await access.HasPermission(user.UserId, "opening.edit", ct)
            });
        });

        app.MapGet("/api/v1/auth/navigation", async (
            ClaimsPrincipal p, IM02Access access, TenantEntitlementService entitlements,
            IOnboardingReadStore readStore, CancellationToken ct) =>
        {
            if (p.IsInRole("PlatformAdmin"))
                return Results.Ok(new { platform = true, modules = new[] { "PLATFORM" }, permissions = Array.Empty<string>() });
            var user = await access.CurrentUser(ct);
            var permissions = await readStore.GetUserPermissionsAsync(user.UserId, ct);
            return Results.Ok(new
            {
                platform = false,
                modules = await entitlements.EnabledModules(ct),
                permissions
            });
        }).RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
    }
}
