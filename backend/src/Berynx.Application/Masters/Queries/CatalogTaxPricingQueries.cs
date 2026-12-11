namespace Berynx.Application.Masters.Queries;

public sealed record ListPlantsQuery;
public sealed record ListProductsQuery(string? Category, string? Search, bool IncludeInactive);
public sealed record ListTaxRatesQuery(string? HsnCode, DateOnly? AsOf);
public sealed record ResolveTaxRateQuery(TaxRateLookup Request);
public sealed record ListCategoryTaxOverridesQuery(Guid? ProductId);
public sealed record ListPriceListsQuery;
public sealed record ListPriceLinesQuery(Guid PriceListId);
public sealed record ResolvePriceQuery(PriceLookup Request);
public sealed record ListRmcRateCardsQuery(Guid? ProductId);
public sealed record ResolveRmcRateCardQuery(RmcLookup Request);

public sealed class CatalogTaxPricingQueryHandlers(IMasterService masters, IMastersReadStore readStore)
{
    public async Task<object> Handle(ListPlantsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        return await readStore.ListPlants(user, ct);
    }

    public async Task<object> Handle(ListProductsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListProducts(query.Category, query.Search, query.IncludeInactive, ct);
    }

    public async Task<object> Handle(ListTaxRatesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListTaxRates(query.HsnCode, query.AsOf, ct);
    }

    public async Task<object> Handle(ResolveTaxRateQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        var result = await masters.ResolveTaxRate(
            query.Request.ProductId,
            query.Request.CustomerCategory,
            query.Request.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow),
            query.Request.SellerGstin,
            query.Request.BuyerGstin,
            query.Request.PlaceOfSupplyStateCode,
            ct);
        return new
        {
            result.ProductId,
            result.HsnCode,
            ratePercent = result.RatePercent,
            source = result.Source,
            result.EffectiveFrom,
            result.EffectiveTo,
            result.Reason,
            sellerGstin = result.SellerGstin,
            buyerGstin = result.BuyerGstin,
            placeOfSupplyStateCode = result.PlaceOfSupplyStateCode
        };
    }

    public async Task<object> Handle(ListCategoryTaxOverridesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListCategoryTaxOverrides(query.ProductId, ct);
    }

    public async Task<object> Handle(ListPriceListsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListPriceLists(ct);
    }

    public async Task<object> Handle(ListPriceLinesQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        var canViewCost = await masters.HasTenantWidePermission(user.UserId, "global.view_cost", ct);
        return await readStore.ListPriceLines(query.PriceListId, canViewCost, ct);
    }

    public async Task<M03ResolvedPrice> Handle(ResolvePriceQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await masters.ResolvePrice(
            query.Request.CustomerPartyId,
            query.Request.ProductId,
            query.Request.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow),
            ct);
    }

    public async Task<object> Handle(ListRmcRateCardsQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        return await readStore.ListRmcRateCards(query.ProductId, ct);
    }

    public async Task<object> Handle(ResolveRmcRateCardQuery query, CancellationToken ct)
    {
        var user = await masters.Require("masters.view", ct);
        await masters.RequireTenantWide(user, "masters.view", ct);
        var row = await masters.ResolveRmc(
            query.Request.ProductId,
            query.Request.Grade.Trim(),
            query.Request.SlumpBand.Trim(),
            query.Request.AdmixtureCode.Trim(),
            query.Request.PumpType.Trim(),
            query.Request.AsOf ?? DateOnly.FromDateTime(DateTime.UtcNow),
            ct,
            query.Request.PriceBasis);
        return new
        {
            row.RateCardId,
            row.ProductId,
            row.Grade,
            row.SlumpBand,
            row.AdmixtureCode,
            row.PumpType,
            row.Rate,
            row.PriceBasis,
            row.AdmixtureChargeTypeId,
            row.PumpChargeTypeId,
            row.EffectiveFrom,
            row.EffectiveTo
        };
    }
}
