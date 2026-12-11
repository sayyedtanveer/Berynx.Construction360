using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02ApprovalLevel : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RuleId { get; set; }
    public int Level { get; set; }
    public Guid? ApproverRoleId { get; set; }
    public Guid? ApproverUserId { get; set; }
    public int SlaMinutes { get; set; }
    public Guid? EscalationRoleId { get; set; }
    public Guid? EscalationUserId { get; set; }
}
