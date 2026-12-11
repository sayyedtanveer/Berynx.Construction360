using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04AssignmentAudit : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid AssignmentAuditId { get; set; }
    public Guid EnquiryId { get; set; }
    public Guid PreviousOwnerUserId { get; set; }
    public Guid NewOwnerUserId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Reason { get; set; } = "";
    public DateTimeOffset At { get; set; }
}
