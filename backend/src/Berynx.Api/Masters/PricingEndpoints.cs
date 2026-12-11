using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class PricingEndpoints
{
    public static void MapPricingEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/price-lists", async (CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPriceListsQuery(), ct)));

        api.MapPost("/price-lists", async (PriceListWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreatePriceListCommand(request), ct)).ToHttpResult());

        api.MapPut("/price-lists/{priceListId:guid}", async (Guid priceListId, PriceListWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdatePriceListCommand(priceListId, request), ct)));

        api.MapPost("/price-lists/{priceListId:guid}/deactivate", async (Guid priceListId, long version,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivatePriceListCommand(priceListId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/price-lists/{priceListId:guid}/lines", async (Guid priceListId,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPriceLinesQuery(priceListId), ct)));

        api.MapPost("/price-lists/{priceListId:guid}/lines", async (Guid priceListId, PriceLineWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpsertPriceLineCommand(priceListId, request), ct)));

        api.MapPost("/prices/resolve", async (PriceLookup request,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ResolvePriceQuery(request), ct)));

        api.MapPost("/prices/request-approval", async (PriceApprovalWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new RequestPriceApprovalCommand(request), ct)).ToHttpResult());

        api.MapGet("/rmc-rate-cards", async (Guid? productId,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListRmcRateCardsQuery(productId), ct)));

        api.MapPost("/rmc-rate-cards", async (RmcRateWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateRmcRateCardCommand(request), ct)).ToHttpResult());

        api.MapPost("/rmc-rate-cards/{rateCardId:guid}/deactivate", async (Guid rateCardId, long version,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateRmcRateCardCommand(rateCardId, version), ct);
            return Results.NoContent();
        });

        api.MapPost("/rmc-rate-cards/resolve", async (RmcLookup request,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ResolveRmcRateCardQuery(request), ct)));
    }
}
