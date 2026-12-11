using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ApprovalTaskAssignment : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RequestId { get; set; }
    public int Level { get; set; }
    public Guid ApproverUserId { get; set; }
    public Guid AssignedByUserId { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
}
