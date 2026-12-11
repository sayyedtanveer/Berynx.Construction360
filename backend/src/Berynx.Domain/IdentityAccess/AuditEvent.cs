using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02AuditEvent : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EventId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string ActorSubject { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public Guid? EntityId { get; set; }
    public string Before { get; set; } = "{}";
    public string After { get; set; } = "{}";
    public string? Reason { get; set; }
    public string? IpAddress { get; set; }
    public string? Device { get; set; }
    public DateTimeOffset At { get; set; }
}
