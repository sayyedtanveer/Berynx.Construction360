using System.Security.Claims;
using Berynx.Api.Common;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;

namespace Berynx.Api.Onboarding;

public static class PlatformSubscriptionEndpoints
{
    public static void MapPlatformSubscriptionEndpoints(this RouteGroupBuilder platform)
    {
        platform.MapGet("/tenants/{tenantId:guid}", async (
            Guid tenantId, GetPlatformTenantDetailHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPlatformTenantDetailQuery(tenantId), ct)).ToHttpResult());

        platform.MapGet("/tenants/{tenantId:guid}/audit", async (
            Guid tenantId, GetPlatformTenantAuditHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPlatformTenantAuditQuery(tenantId), ct)).ToHttpResult());

        platform.MapPut("/tenants/{tenantId:guid}/subscription", async (
            Guid tenantId, M01SubscriptionAssignment request, ClaimsPrincipal principal,
            HttpContext http, AssignSubscriptionHandler handler, CancellationToken ct) =>
        {
            var (_, actorIdentityId, actorEmail) = OnboardingHttpOrigin.Actor(principal);
            return (await handler.HandleAsync(new AssignSubscriptionCommand(
                tenantId, request, actorIdentityId, actorEmail, OnboardingHttpOrigin.From(http)), ct)).ToHttpResult();
        });

        platform.MapPost("/tenants/{tenantId:guid}/subscription/{action}", async (
            Guid tenantId, string action, M01SubscriptionAction request, ClaimsPrincipal principal,
            HttpContext http, ChangeSubscriptionStatusHandler handler, CancellationToken ct) =>
        {
            var (_, actorIdentityId, actorEmail) = OnboardingHttpOrigin.Actor(principal);
            return (await handler.HandleAsync(new ChangeSubscriptionStatusCommand(
                tenantId, action, request, actorIdentityId, actorEmail, OnboardingHttpOrigin.From(http)), ct)).ToHttpResult();
        });
    }
}
