using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04AssignmentRule : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RuleId { get; set; }
    public string Source { get; set; } = "";
    public string? RegionStateCode { get; set; }
    public Guid OwnerUserId { get; set; }
    public int Priority { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
