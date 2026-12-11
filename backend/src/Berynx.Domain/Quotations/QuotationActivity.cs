using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quotations;

public sealed class M05QuotationActivity : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ActivityId { get; set; }
    public Guid QuotationId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
    public DateTimeOffset At { get; set; }
}
