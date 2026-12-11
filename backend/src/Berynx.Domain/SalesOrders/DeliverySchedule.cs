using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06DeliverySchedule : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ScheduleId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public decimal Quantity { get; set; }
    public DateOnly DeliveryDate { get; set; }
    public string? TimeWindow { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? PreferredPlantId { get; set; }
    public string OperationalNotes { get; set; } = "";
    public string Status { get; set; } = "Planned";
    public Guid? ApprovalRequestId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
