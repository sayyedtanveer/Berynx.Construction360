using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Delivery;

public sealed class M08TripEvent : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EventId { get; set; }
    public Guid TripId { get; set; }
    public Guid ActorUserId { get; set; }
    public string EventType { get; set; } = "";
    public string FromStatus { get; set; } = "";
    public string ToStatus { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
    public DateTimeOffset DeviceAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public string ActionId { get; set; } = "";
}
