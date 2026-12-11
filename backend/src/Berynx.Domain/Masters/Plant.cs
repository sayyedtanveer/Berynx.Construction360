using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Plant : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PlantId { get; set; }
    public Guid SupplierPartyId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string StateCode { get; set; } = "";
    public decimal? CapacityPerHour { get; set; }
    public string GradesJson { get; set; } = "[]";
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
