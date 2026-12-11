using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Site : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SiteId { get; set; }
    public Guid CustomerPartyId { get; set; }
    public Guid? BranchId { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string StateCode { get; set; } = "";
    public string? Gstin { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public Guid? DefaultPlantId { get; set; }
    public string AccessNotes { get; set; } = "";
    public string Status { get; set; } = "Active";
    public long Version { get; set; } = 1;
    public DateTimeOffset UpdatedAt { get; set; }
}
