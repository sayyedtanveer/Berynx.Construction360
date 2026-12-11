using Berynx.Api.Common;
using Berynx.Application.Promotion;
using Berynx.Application.Promotion.Commands;
using Berynx.Application.Promotion.Queries;

namespace Berynx.Api.Promotion;

public static class PromotionCatalogueEndpoints
{
    public static void MapPromotionCatalogueEndpoints(this RouteGroupBuilder api, WebApplication app)
    {
        api.MapGet("/catalogue", async (PromotionQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListCatalogueQuery(), ct)));

        api.MapPost("/catalogue", async (M17CatalogueItemRequest request,
            PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new SaveCatalogueItemCommand(request), ct)).ToHttpResult());

        app.MapGet("/public/m17/{tenantId:guid}/catalogue", async (Guid tenantId,
            PromotionQueryHandlers handlers, CancellationToken ct) =>
        {
            var result = await handlers.Handle(new GetPublicCatalogueQuery(tenantId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        })
        .AllowAnonymous()
        .RequireRateLimiting("m17-public");
    }
}
