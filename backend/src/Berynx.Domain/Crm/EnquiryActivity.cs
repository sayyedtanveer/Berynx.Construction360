using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Crm;

public sealed class M04EnquiryActivity : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ActivityId { get; set; }
    public Guid EnquiryId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Kind { get; set; } = "";
    public string Channel { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTimeOffset At { get; set; }
}
