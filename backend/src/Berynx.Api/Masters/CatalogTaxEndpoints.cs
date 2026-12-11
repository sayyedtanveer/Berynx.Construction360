using Berynx.Api.Common;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;

namespace Berynx.Api.Masters;

public static class CatalogTaxEndpoints
{
    public static void MapCatalogTaxEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/plants", async (CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListPlantsQuery(), ct)));

        api.MapPost("/plants", async (PlantWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreatePlantCommand(request), ct)).ToHttpResult());

        api.MapPut("/plants/{plantId:guid}", async (Guid plantId, PlantWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdatePlantCommand(plantId, request), ct)));

        api.MapPost("/plants/{plantId:guid}/deactivate", async (Guid plantId, long version,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivatePlantCommand(plantId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/products", async (string? category, string? search, bool includeInactive,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListProductsQuery(category, search, includeInactive), ct)));

        api.MapPost("/products", async (ProductWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateProductCommand(request), ct)).ToHttpResult());

        api.MapPut("/products/{productId:guid}", async (Guid productId, ProductWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new UpdateProductCommand(productId, request), ct)));

        api.MapPost("/products/{productId:guid}/deactivate", async (Guid productId, long version,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateProductCommand(productId, version), ct);
            return Results.NoContent();
        });

        api.MapGet("/tax-rates", async (string? hsnCode, DateOnly? asOf,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListTaxRatesQuery(hsnCode, asOf), ct)));

        api.MapPost("/tax-rates", async (TaxRateWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateTaxRateCommand(request), ct)).ToHttpResult());

        api.MapPost("/tax-rates/{taxRateId:guid}/deactivate", async (Guid taxRateId, long version,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
        {
            await handlers.Handle(new DeactivateTaxRateCommand(taxRateId, version), ct);
            return Results.NoContent();
        });

        api.MapPost("/tax-rates/resolve", async (TaxRateLookup request,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ResolveTaxRateQuery(request), ct)));

        api.MapGet("/category-tax-overrides", async (Guid? productId,
            CatalogTaxPricingQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListCategoryTaxOverridesQuery(productId), ct)));

        api.MapPost("/category-tax-overrides", async (CategoryTaxOverrideWrite request,
            CatalogTaxPricingCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateCategoryTaxOverrideCommand(request), ct)).ToHttpResult());
    }
}
