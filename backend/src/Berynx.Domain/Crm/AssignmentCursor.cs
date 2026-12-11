using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04AssignmentCursor : ITenantOwned
{
    public Guid TenantId { get; set; }
    public string Source { get; set; } = "";
    public Guid? LastOwnerUserId { get; set; }
}
