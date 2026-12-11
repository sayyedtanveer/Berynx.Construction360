using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Delivery;

public sealed class M08DriverAction : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DriverActionId { get; set; }
    public Guid TripId { get; set; }
    public Guid? DriverId { get; set; }
    public string ActionId { get; set; } = "";
    public string ActionType { get; set; } = "";
    public string State { get; set; } = "Sent";
    public string? RejectionReason { get; set; }
    public DateTimeOffset DeviceAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}
