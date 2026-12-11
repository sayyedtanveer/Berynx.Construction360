using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ApprovalDecision : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DecisionId { get; set; }
    public Guid RequestId { get; set; }
    public Guid ActorUserId { get; set; }
    public int Level { get; set; }
    public string Decision { get; set; } = "";
    public string? Comment { get; set; }
    public DateTimeOffset At { get; set; }
}
