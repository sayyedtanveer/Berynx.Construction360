using System.Security.Claims;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;
using Berynx.Domain.Onboarding;

namespace Berynx.Api.Onboarding;

public static class OpeningBalanceEndpoints
{
    public static void MapOpeningBalanceEndpoints(this RouteGroupBuilder balances)
    {
        balances.MapGet("", async (GetOpeningBalancesHandler handler, CancellationToken ct) =>
            await handler.HandleAsync(new GetOpeningBalancesQuery(), ct));

        balances.MapPost("", async (
            Command c, ClaimsPrincipal p, HttpContext http,
            SaveOpeningBalancesHandler handler, CancellationToken ct) =>
        {
            var (actorSubject, _, _) = OnboardingHttpOrigin.Actor(p);
            await handler.SaveAsync(new SaveOpeningBalancesCommand(c, actorSubject, OnboardingHttpOrigin.From(http)), ct);
            return Results.NoContent();
        });

        balances.MapPost("/preview", (OpeningItem[] rows) => OpeningWorkbook.Preview(rows));
        balances.MapPost("/excel", async (HttpRequest request) => await OpeningWorkbook.Read(request.Body));
    }
}
