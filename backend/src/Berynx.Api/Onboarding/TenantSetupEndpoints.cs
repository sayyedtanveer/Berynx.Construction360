using System.Security.Claims;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;
using Berynx.Domain.Onboarding;

namespace Berynx.Api.Onboarding;

public static class TenantSetupEndpoints
{
    public static void MapTenantSetupEndpoints(this RouteGroupBuilder tenant)
    {
        tenant.MapGet("", async (GetTenantViewHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(new GetTenantViewQuery(), ct));

        tenant.MapPost("/steps/{step:int}", async (
            int step, Command c, ClaimsPrincipal p, HttpContext http,
            SaveSetupStepHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, _, _) = OnboardingHttpOrigin.Actor(p);
            await handler.SaveAsync(new SaveSetupStepCommand(step, c, actorSubject, OnboardingHttpOrigin.From(http)), ct);
            return Results.NoContent();
        });

        tenant.MapPost("/number-preview", (M01Preview r) =>
            new { number = SetupRules.Number(r.Series, r.StartMonth, DateOnly.FromDateTime(DateTime.UtcNow), 1) });

        tenant.MapPost("/go-live", async (
            M01VersionRequest r, ClaimsPrincipal p, HttpContext http,
            GoLiveHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, _, _) = OnboardingHttpOrigin.Actor(p);
            await handler.GoLiveAsync(new GoLiveCommand(r.Version, actorSubject, OnboardingHttpOrigin.From(http)), ct);
            return Results.NoContent();
        });

        tenant.MapGet("/usage", async (GetTenantUsageHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(new GetTenantUsageQuery(), ct));

        tenant.MapGet("/export", async (
            ClaimsPrincipal p, HttpContext http, ExportTenantHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, _, _) = OnboardingHttpOrigin.Actor(p);
            var export = await handler.HandleAsync(new ExportTenantCommand(actorSubject, OnboardingHttpOrigin.From(http)), ct);
            return export.IsGone
                ? Results.StatusCode(410)
                : Results.File(export.ZipBytes!, "application/zip", "tenant-export.zip");
        });
    }
}
