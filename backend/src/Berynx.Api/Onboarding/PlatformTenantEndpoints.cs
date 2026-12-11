using System.Security.Claims;
using Berynx.Api.Common;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;
using Berynx.Domain.Onboarding;

namespace Berynx.Api.Onboarding;

public static class PlatformTenantEndpoints
{
    public static void MapPlatformTenantEndpoints(this RouteGroupBuilder platform)
    {
        platform.MapGet("", async (int? page, ListTenantsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListTenantsQuery(page), ct)).ToHttpResult());

        platform.MapPost("", async (
            M01TenantProvisionRequest r, ClaimsPrincipal p, HttpContext http,
            ProvisionTenantHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, actorIdentityId, actorEmail) = OnboardingHttpOrigin.Actor(p);
            return (await handler.HandleAsync(new ProvisionTenantCommand(
                r, actorSubject, actorIdentityId, actorEmail, OnboardingHttpOrigin.From(http)), ct)).ToHttpResult();
        });

        platform.MapGet("/{id:guid}/first-invitation", (Guid id, HttpContext http,
            PlatformFirstInvitationService service, CancellationToken ct) => service.Get(id, http, ct));
        platform.MapPost("/{id:guid}/first-invitation/{action}", (Guid id, string action,
            HttpContext http, PlatformFirstInvitationService service, CancellationToken ct) =>
                service.Change(id, action, http, ct));

        platform.MapPost("/{id:guid}/status", async (
            Guid id, Command c, ClaimsPrincipal p, HttpContext http,
            ChangeLegacyTenantStatusHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, actorIdentityId, actorEmail) = OnboardingHttpOrigin.Actor(p);
            var result = await handler.HandleAsync(new ChangeLegacyTenantStatusCommand(
                id, c, actorSubject, actorIdentityId, actorEmail, OnboardingHttpOrigin.From(http)), ct);
            return result.Kind == Berynx.Application.Common.ApplicationResultKind.Ok
                ? Results.NoContent()
                : result.ToHttpResult();
        });
    }
}
