using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Equipment : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EquipmentId { get; set; }
    public string Name { get; set; } = "";
    public string EquipmentType { get; set; } = "";
    public string PumpType { get; set; } = "";
    public decimal? Capacity { get; set; }
    public string? CapacityUnitCode { get; set; }
    public Guid? OwnerPartyId { get; set; }
    public DateOnly? InsuranceExpiresOn { get; set; }
    public DateOnly? FitnessExpiresOn { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
