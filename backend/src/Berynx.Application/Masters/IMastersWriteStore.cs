using Berynx.Application.Common;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.Masters;

public interface IMastersWriteStore
{
    Task<ApplicationResult> CreateParty(M02User user, PartyWrite request, CancellationToken ct);
    Task<object> UpdateParty(M02User user, Guid partyId, PartyWrite request, CancellationToken ct);
    Task DeactivateParty(M02User user, Guid partyId, long version, CancellationToken ct);
    Task<object> MergeParty(M02User user, Guid partyId, MergePartyWrite request, CancellationToken ct);
    Task<ApplicationResult> RequestCreditOverride(M02User user, Guid partyId, CreditOverrideWrite request, CancellationToken ct);
    Task<ApplicationResult> CreatePartyBankAccount(M02User user, Guid tenantId, PartyBankAccountWrite request, CancellationToken ct);
    Task<object> UpdatePartyBankAccount(M02User user, Guid tenantId, Guid bankAccountId, PartyBankAccountUpdate request, CancellationToken ct);
    Task DeactivatePartyBankAccount(M02User user, Guid bankAccountId, long version, CancellationToken ct);

    Task<ApplicationResult> CreateSite(M02User user, SiteWrite request, CancellationToken ct);
    Task<object> UpdateSite(M02User user, Guid siteId, SiteWrite request, CancellationToken ct);
    Task DeactivateSite(M02User user, Guid siteId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateContact(M02User user, ContactWrite request, CancellationToken ct);
    Task<object> UpdateContact(M02User user, Guid contactId, ContactWrite request, CancellationToken ct);
    Task DeactivateContact(M02User user, Guid contactId, long version, CancellationToken ct);

    Task<ApplicationResult> CreatePlant(M02User user, PlantWrite request, CancellationToken ct);
    Task<object> UpdatePlant(M02User user, Guid plantId, PlantWrite request, CancellationToken ct);
    Task DeactivatePlant(M02User user, Guid plantId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateProduct(M02User user, ProductWrite request, CancellationToken ct);
    Task<object> UpdateProduct(M02User user, Guid productId, ProductWrite request, CancellationToken ct);
    Task DeactivateProduct(M02User user, Guid productId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateTaxRate(M02User user, TaxRateWrite request, CancellationToken ct);
    Task DeactivateTaxRate(M02User user, Guid taxRateId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateCategoryTaxOverride(M02User user, CategoryTaxOverrideWrite request, CancellationToken ct);

    Task<ApplicationResult> CreatePriceList(M02User user, PriceListWrite request, CancellationToken ct);
    Task<object> UpdatePriceList(M02User user, Guid priceListId, PriceListWrite request, CancellationToken ct);
    Task DeactivatePriceList(M02User user, Guid priceListId, long version, CancellationToken ct);
    Task<object> UpsertPriceLine(M02User user, Guid priceListId, PriceLineWrite request, CancellationToken ct);
    Task<ApplicationResult> RequestPriceApproval(M02User user, PriceApprovalWrite request, CancellationToken ct);
    Task<ApplicationResult> CreateRmcRateCard(M02User user, RmcRateWrite request, CancellationToken ct);
    Task DeactivateRmcRateCard(M02User user, Guid rateCardId, long version, CancellationToken ct);

    Task<ApplicationResult> CreateVehicle(M02User user, VehicleWrite request, CancellationToken ct);
    Task<object> UpdateVehicle(M02User user, Guid vehicleId, VehicleWrite request, CancellationToken ct);
    Task DeactivateVehicle(M02User user, Guid vehicleId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateDriver(M02User user, DriverWrite request, CancellationToken ct);
    Task<object> UpdateDriver(M02User user, Guid driverId, DriverWrite request, CancellationToken ct);
    Task DeactivateDriver(M02User user, Guid driverId, long version, CancellationToken ct);
    Task<ApplicationResult> CreateEquipment(M02User user, EquipmentWrite request, CancellationToken ct);
    Task<object> UpdateEquipment(M02User user, Guid equipmentId, EquipmentWrite request, CancellationToken ct);
    Task DeactivateEquipment(M02User user, Guid equipmentId, long version, CancellationToken ct);
    Task<object> RefreshFleetExpiryNotifications(M02User user, int? days, CancellationToken ct);
    Task<ApplicationResult> RequestFleetOverride(M02User user, Guid vehicleId, CreditOverrideWrite request, CancellationToken ct);

    Task<ApplicationResult> CreateUnit(M02User user, UnitWrite request, CancellationToken ct);
    Task<object> UpdateUnit(M02User user, string unitCode, UnitWrite request, CancellationToken ct);
    Task DeactivateUnit(M02User user, string unitCode, long version, CancellationToken ct);
    Task<ApplicationResult> CreateConversion(M02User user, ConversionWrite request, CancellationToken ct);
    Task DeactivateConversion(M02User user, Guid conversionId, long version, CancellationToken ct);
    Task<object> CreatePaymentTerm(M02User user, PaymentTermWrite request, CancellationToken ct);
    Task DeactivatePaymentTerm(M02User user, Guid paymentTermId, long version, CancellationToken ct);
    Task<object> CreateChargeType(M02User user, ChargeTypeWrite request, CancellationToken ct);
    Task DeactivateChargeType(M02User user, Guid chargeTypeId, long version, CancellationToken ct);
    Task ReplaceOnboardingAccounts(M02User user, long version, OnboardingAccountWrite[] accounts, CancellationToken ct);

    Task<string[][]> ExportProductEdits(M02User user, string? search, CancellationToken ct);
    Task<string[][]> ExportPaymentTermEdits(M02User user, string? search, CancellationToken ct);
    Task<object> PreviewImport(M02User user, string entityType, ImportUploadFile file, CancellationToken ct);
    Task<object> ConfirmImport(M02User user, Guid batchId, ConfirmImportWrite request, CancellationToken ct);
    Task<object> UndoImport(M02User user, Guid batchId, CancellationToken ct);
}
