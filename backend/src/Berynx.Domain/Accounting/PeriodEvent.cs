using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Accounting;

public sealed class M12PeriodEvent : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EventId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public Guid ActorUserId { get; set; }
    public string EventType { get; set; } = "";
    public string Reason { get; set; } = "";
    public DateTimeOffset OccurredAt { get; set; }
}
