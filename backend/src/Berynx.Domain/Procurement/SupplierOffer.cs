using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07SupplierOffer : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid OfferId { get; set; }
    public Guid BranchId { get; set; }
    public Guid SupplierPartyId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? PlantId { get; set; }
    public string PurchaseUnitCode { get; set; } = "";
    public decimal Rate { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public decimal MinimumQuantity { get; set; }
    public int? LeadTimeDays { get; set; }
    public string PaymentTerms { get; set; } = "";
    public decimal? Discount { get; set; }
    public decimal? Freight { get; set; }
    public decimal? Loading { get; set; }
    public decimal? Unloading { get; set; }
    public decimal? Pumping { get; set; }
    public decimal? OtherCharges { get; set; }
    public decimal? Tax { get; set; }
    public decimal? RecoverableTax { get; set; }
    public string ServiceArea { get; set; } = "";
    public string Availability { get; set; } = "Unknown";
    public bool Preferred { get; set; }
    public bool Active { get; set; } = true;
    public long Version { get; set; } = 1;
}
