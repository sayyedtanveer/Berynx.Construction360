using Berynx.Domain.Masters;

namespace Berynx.Application.Masters;

public sealed record ResolvedPriceResult(
    Guid PriceListId,
    string Name,
    string Precedence,
    decimal Rate,
    decimal? MinimumRate,
    decimal? MinimumMarginPercent,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    bool ProposedRateBelowMinimum);

public sealed record ResolvedTaxRateResult(
    Guid ProductId,
    string HsnCode,
    decimal RatePercent,
    string Source,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo,
    string Reason,
    string SellerGstin,
    string? BuyerGstin,
    string? PlaceOfSupplyStateCode,
    Guid? SourceRateId);

public interface IMasterPricingResolver
{
    Task<M03RmcRateCard> ResolveRmcAsync(
        Guid productId,
        string grade,
        string slumpBand,
        string admixtureCode,
        string pumpType,
        DateOnly asOf,
        CancellationToken cancellationToken,
        string priceBasis = "ExPlant");

    Task<ResolvedPriceResult> ResolvePriceAsync(
        Guid customerPartyId,
        Guid productId,
        DateOnly asOf,
        CancellationToken cancellationToken,
        decimal? proposedRate = null,
        string priceBasis = "ExPlant");

    Task<ResolvedTaxRateResult> ResolveTaxRateAsync(
        Guid productId,
        string? customerCategory,
        DateOnly asOf,
        string? sellerGstin,
        string? buyerGstin,
        string? placeOfSupplyStateCode,
        CancellationToken cancellationToken);
}
