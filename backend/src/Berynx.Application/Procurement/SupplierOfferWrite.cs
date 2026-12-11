namespace Berynx.Application.Procurement;

public sealed record SupplierOfferWrite(Guid BranchId, Guid SupplierPartyId, Guid ProductId, Guid? PlantId,
    string PurchaseUnitCode, decimal Rate, DateOnly EffectiveFrom, DateOnly? EffectiveTo, decimal MinimumQuantity,
    int? LeadTimeDays, string? PaymentTerms, decimal? Freight, bool Preferred, bool Active, long Version,
    decimal? Discount = null, decimal? Loading = null, decimal? Unloading = null, decimal? Pumping = null,
    decimal? OtherCharges = null, decimal? Tax = null, decimal? RecoverableTax = null,
    string? ServiceArea = null, string? Availability = null);
