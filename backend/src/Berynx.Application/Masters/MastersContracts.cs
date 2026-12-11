using Berynx.Domain.Masters;

namespace Berynx.Application.Masters;

public sealed record PartyWrite(
    string LegalName, string? TradeName, string PartyType, string? Gstin, string? Pan,
    string? CustomerCategory, string? City, string? StateCode, string? BillingAddress,
    string? CustomerGroup, decimal CreditLimit, int CreditDays, Guid? PaymentTermId,
    Guid? DefaultPriceListId, string CreditPolicy,
    string CreditStatus, bool IsMsme, string? UdyamNumber, string? TdsCategory, string[] Roles, long Version,
    Guid? SalespersonUserId = null, string? TagsJson = null, string? BillingMode = null);

public sealed record SiteWrite(Guid CustomerPartyId, Guid? BranchId, string Name, string Address, string City,
    string StateCode, string? Gstin, decimal? Latitude, decimal? Longitude, Guid? DefaultPlantId,
    string AccessNotes, string Status, long Version);

public sealed record ContactWrite(Guid PartyId, Guid? SiteId, string Name, string Role, string? Email,
    string? Mobile, bool EmailConsent, bool SmsConsent, bool WhatsAppConsent, string? ConsentSource, long Version);

public sealed record PlantWrite(Guid SupplierPartyId, Guid? BranchId, string Name, string Address, string City,
    string StateCode, decimal? CapacityPerHour, string[]? Grades, long Version = 0);

public sealed record ProductWrite(string? Code, string Name, string Category, string HsnCode,
    string BaseUnitCode, string CategoryAttributesJson, string QualityReference, bool Traceable, long Version);

public sealed record TaxRateWrite(string HsnCode, decimal RatePercent, DateOnly EffectiveFrom,
    DateOnly? EffectiveTo, string Reason, long Version = 0);

public sealed record TaxRateLookup(
    Guid ProductId, string? CustomerCategory, DateOnly? AsOf,
    string? SellerGstin = null, string? BuyerGstin = null, string? PlaceOfSupplyStateCode = null);

public sealed record CategoryTaxOverrideWrite(Guid ProductId, string CustomerCategory, decimal RatePercent,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, string Reason);

public sealed record PriceListWrite(string Name, Guid? CustomerPartyId, string? CustomerGroup, bool IsDefault,
    DateOnly ValidFrom, DateOnly? ValidTo, long Version, string PriceBasis = "ExPlant");

public sealed record PriceLineWrite(Guid ProductId, decimal Rate, decimal? MinimumRate,
    decimal? MinimumMarginPercent, long Version);

public sealed record PriceLookup(Guid CustomerPartyId, Guid ProductId, DateOnly? AsOf);

public sealed record PriceApprovalWrite(Guid CustomerPartyId, Guid ProductId, decimal ProposedRate,
    decimal Quantity, decimal? MarginPercent, string Reason);

public sealed record RmcRateWrite(Guid ProductId, string Grade, string SlumpBand, string AdmixtureCode,
    string PumpType, decimal Rate, Guid? AdmixtureChargeTypeId, Guid? PumpChargeTypeId,
    DateOnly EffectiveFrom, DateOnly? EffectiveTo, long Version, string PriceBasis = "ExPlant");

public sealed record RmcLookup(Guid ProductId, string Grade, string SlumpBand, string AdmixtureCode,
    string PumpType, DateOnly? AsOf, string PriceBasis = "ExPlant");

public sealed record UnitWrite(string UnitCode, string Name, string Symbol, long Version = 0);
public sealed record ConversionWrite(string FromUnitCode, string ToUnitCode, decimal Factor, long Version = 0);
public sealed record PaymentTermWrite(string Name, int DueDays, string? LedgerCode, long Version);

public sealed record ChargeTypeWrite(string Code, string Name, string? LedgerCode, string? HsnCode,
    decimal? DefaultSurchargeRate, decimal? DefaultTaxRatePercent, long Version);

public sealed record VehicleWrite(string RegistrationNumber, string Type, decimal Capacity,
    string CapacityUnitCode, string Ownership, Guid? TransporterPartyId, DateOnly? InsuranceExpiresOn,
    DateOnly? PucExpiresOn, DateOnly? FitnessExpiresOn, long Version);

public sealed record DriverWrite(string Name, string Mobile, string LicenceNumber, DateOnly LicenceExpiresOn,
    Guid? VehicleId, long Version);

public sealed record EquipmentWrite(string Name, string EquipmentType, string PumpType, decimal? Capacity,
    string? CapacityUnitCode, Guid? OwnerPartyId, DateOnly? InsuranceExpiresOn, DateOnly? FitnessExpiresOn,
    long Version);

public sealed record CreditOverrideWrite(string Reason, decimal Amount, decimal? MarginPercent);

public sealed record PartyBankAccountWrite(Guid PartyId, string AccountHolder, string AccountNumber,
    string Ifsc, string? BankName, bool IsPrimary);

public sealed record PartyBankAccountUpdate(
    string AccountHolder, string? AccountNumber, string Ifsc, string? BankName, bool IsPrimary, long Version);

public sealed record MergePartyWrite(Guid SurvivorPartyId, long SourceVersion, long SurvivorVersion, string Reason);
public sealed record ConfirmImportWrite(string DuplicateHandling);

public sealed record OnboardingAccountWrite(string Name, string Kind, string? Upi, string? AccountNumber,
    string? Ifsc);

public sealed record FleetExpiryAlertDto(
    string Type, Guid Id, string Name, string Document, DateOnly ExpiresOn, int DaysRemaining, string Urgency);

public sealed record ImportUploadFile(string FileName, long Length, Stream Content);

public sealed record MasterCapabilitiesDto(bool CanCreate, bool CanEdit, bool CanDeactivate, bool CanViewAudit);
