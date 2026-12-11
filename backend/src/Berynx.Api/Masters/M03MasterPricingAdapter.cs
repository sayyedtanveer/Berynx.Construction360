using Berynx.Application.Masters;
using Berynx.Domain.Masters;

namespace Berynx.Api.Masters;

public sealed class M03MasterPricingAdapter(M03MasterService masters) : IMasterPricingResolver
{
    public Task<M03RmcRateCard> ResolveRmcAsync(
        Guid productId,
        string grade,
        string slumpBand,
        string admixtureCode,
        string pumpType,
        DateOnly asOf,
        CancellationToken cancellationToken,
        string priceBasis = "ExPlant") =>
        masters.ResolveRmc(productId, grade, slumpBand, admixtureCode, pumpType, asOf, cancellationToken, priceBasis);

    public async Task<ResolvedPriceResult> ResolvePriceAsync(
        Guid customerPartyId,
        Guid productId,
        DateOnly asOf,
        CancellationToken cancellationToken,
        decimal? proposedRate = null,
        string priceBasis = "ExPlant")
    {
        var r = await masters.ResolvePrice(customerPartyId, productId, asOf, cancellationToken, proposedRate, priceBasis);
        return new ResolvedPriceResult(
            r.PriceListId, r.Name, r.Precedence, r.Rate, r.MinimumRate,
            r.MinimumMarginPercent, r.ValidFrom, r.ValidTo, r.ProposedRateBelowMinimum);
    }

    public async Task<ResolvedTaxRateResult> ResolveTaxRateAsync(
        Guid productId,
        string? customerCategory,
        DateOnly asOf,
        string? sellerGstin,
        string? buyerGstin,
        string? placeOfSupplyStateCode,
        CancellationToken cancellationToken)
    {
        var r = await masters.ResolveTaxRate(
            productId, customerCategory, asOf, sellerGstin, buyerGstin, placeOfSupplyStateCode, cancellationToken);
        return new ResolvedTaxRateResult(
            r.ProductId, r.HsnCode, r.RatePercent, r.Source, r.EffectiveFrom, r.EffectiveTo,
            r.Reason, r.SellerGstin, r.BuyerGstin, r.PlaceOfSupplyStateCode, r.SourceRateId);
    }
}
