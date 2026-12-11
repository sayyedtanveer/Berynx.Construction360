using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Documents;

public sealed class M18DocumentEvent : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EventId { get; set; }
    public Guid DocumentId { get; set; }
    public Guid TripId { get; set; }
    public Guid ActorUserId { get; set; }
    public string EventType { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; }
}
