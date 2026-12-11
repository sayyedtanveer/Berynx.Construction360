using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Unit : ITenantOwned
{
    public Guid TenantId { get; set; }
    public string UnitCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string Symbol { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
