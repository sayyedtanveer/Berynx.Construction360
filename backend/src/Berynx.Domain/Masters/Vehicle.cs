using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Vehicle : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid VehicleId { get; set; }
    public string RegistrationNumber { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Capacity { get; set; }
    public string CapacityUnitCode { get; set; } = "";
    public string Ownership { get; set; } = "Own";
    public Guid? TransporterPartyId { get; set; }
    public DateOnly? InsuranceExpiresOn { get; set; }
    public DateOnly? PucExpiresOn { get; set; }
    public DateOnly? FitnessExpiresOn { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
