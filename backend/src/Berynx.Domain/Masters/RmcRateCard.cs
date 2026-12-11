using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03RmcRateCard : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RateCardId { get; set; }
    public Guid ProductId { get; set; }
    public string Grade { get; set; } = "";
    public string SlumpBand { get; set; } = "";
    public string AdmixtureCode { get; set; } = "";
    public string PumpType { get; set; } = "";
    public decimal Rate { get; set; }
    public string PriceBasis { get; set; } = "ExPlant";
    public Guid? AdmixtureChargeTypeId { get; set; }
    public Guid? PumpChargeTypeId { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public bool IsApproved { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
