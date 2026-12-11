using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;

namespace Berynx.Application.Masters;

public sealed record M03ResolvedPrice(
    Guid PriceListId,
    string Name,
    string Precedence,
    decimal Rate,
    decimal? MinimumRate,
    decimal? MinimumMarginPercent,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    bool ProposedRateBelowMinimum);

public sealed record M03ResolvedTaxRate(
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

public interface IMasterService
{
    Task<M02User> Require(string permission, CancellationToken cancellationToken);
    Task RequireTenantWide(M02User user, string permission, CancellationToken cancellationToken);
    Task RequireBranch(M02User user, string permission, Guid? branchId, Guid? plantId, CancellationToken cancellationToken);
    Task<bool> HasPermission(Guid userId, string permission, CancellationToken cancellationToken);
    Task<bool> HasTenantWidePermission(Guid userId, string permission, CancellationToken cancellationToken);
    void Audit(M02User user, string action, string entityType, Guid entityId, object? before, object? after, string? reason = null);
    Task<M03ResolvedPrice> ResolvePrice(
        Guid customerPartyId,
        Guid productId,
        DateOnly asOf,
        CancellationToken cancellationToken,
        decimal? proposedRate = null,
        string priceBasis = "ExPlant");
    Task<M03ResolvedTaxRate> ResolveTaxRate(
        Guid productId,
        string? customerCategory,
        DateOnly asOf,
        string? sellerGstin,
        string? buyerGstin,
        string? placeOfSupplyStateCode,
        CancellationToken cancellationToken);
    Task<M03RmcRateCard> ResolveRmc(
        Guid productId,
        string grade,
        string slumpBand,
        string admixtureCode,
        string pumpType,
        DateOnly asOf,
        CancellationToken cancellationToken,
        string priceBasis = "ExPlant");
}
