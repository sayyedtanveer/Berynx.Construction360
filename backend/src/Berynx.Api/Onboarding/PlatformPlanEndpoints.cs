using Berynx.Api.Common;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;

namespace Berynx.Api.Onboarding;

public static class PlatformPlanEndpoints
{
    public static void MapPlatformPlanEndpoints(this RouteGroupBuilder platform)
    {
        platform.MapGet("/plans", async (ListPlansHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListPlansQuery(), ct)).ToHttpResult());

        platform.MapPost("/plans", async (M01PlanWrite request, CreatePlanHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreatePlanCommand(request), ct)).ToHttpResult());

        platform.MapPut("/plans/{code}", async (
            string code, M01PlanWrite request, UpdatePlanHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new UpdatePlanCommand(code, request), ct)).ToHttpResult());

        platform.MapGet("/modules", async (ListModulesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListModulesQuery(), ct)).ToHttpResult());
    }
}
