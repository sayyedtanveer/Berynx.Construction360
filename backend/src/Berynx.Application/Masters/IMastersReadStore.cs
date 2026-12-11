using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.Masters;

public interface IMastersReadStore
{
    Task<object> ListParties(string? role, string? search, CancellationToken ct);
    Task<object> FindPartyDuplicates(Guid partyId, CancellationToken ct);
    Task<object> FindPartyMobileDuplicates(string mobile, CancellationToken ct);
    Task<object> GetCustomer360(Guid partyId, M02User user, CancellationToken ct);
    Task<object> ListPartyBankAccounts(Guid partyId, Guid tenantId, CancellationToken ct);
    Task<object> PartyBankAccountAudit(Guid partyId, CancellationToken ct);

    Task<object> ListSites(Guid? customerPartyId, M02User user, CancellationToken ct);
    Task<object> ListContacts(Guid? partyId, CancellationToken ct);

    Task<object> ListPlants(M02User user, CancellationToken ct);
    Task<object> ListProducts(string? category, string? search, bool includeInactive, CancellationToken ct);
    Task<object> ListTaxRates(string? hsnCode, DateOnly? asOf, CancellationToken ct);
    Task<object> ListCategoryTaxOverrides(Guid? productId, CancellationToken ct);

    Task<object> ListPriceLists(CancellationToken ct);
    Task<object> ListPriceLines(Guid priceListId, bool canViewCost, CancellationToken ct);
    Task<object> ListRmcRateCards(Guid? productId, CancellationToken ct);

    Task<object> ListVehicles(bool includeInactive, CancellationToken ct);
    Task<object> ListDrivers(bool includeInactive, CancellationToken ct);
    Task<object> ListEquipment(bool includeInactive, CancellationToken ct);
    Task<FleetExpiryAlertDto[]> GetFleetExpiries(int? days, CancellationToken ct);
    Task<object> CheckDispatchEligibility(Guid vehicleId, CancellationToken ct);
    Task<object> CheckDriverEligibility(Guid driverId, CancellationToken ct);
    Task<object> CheckEquipmentEligibility(Guid equipmentId, CancellationToken ct);

    Task<object> ListUnits(bool includeInactive, CancellationToken ct);
    Task<object> ListConversions(bool includeInactive, CancellationToken ct);
    Task<object> ListPaymentTerms(bool includeInactive, CancellationToken ct);
    Task<object> ListChargeTypes(bool includeInactive, CancellationToken ct);
    Task<object> ListOnboardingAccounts(CancellationToken ct);
    Task<object> ListImportHistory(string entityType, CancellationToken ct);
}
