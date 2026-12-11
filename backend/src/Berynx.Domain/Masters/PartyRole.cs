using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PartyRole : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PartyId { get; set; }
    public string RoleCode { get; set; } = "";
}
