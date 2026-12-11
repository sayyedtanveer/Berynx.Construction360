using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06Activity : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ActivityId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid ActorUserId { get; set; }
    public string Action { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
    public DateTimeOffset At { get; set; }
}
