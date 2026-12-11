using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Delivery;

public sealed class M08Pour : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PourId { get; set; }
    public Guid ScheduleId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? PlantId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public string CustomerNameSnapshot { get; set; } = "";
    public string SiteNameSnapshot { get; set; } = "";
    public string ProductCategorySnapshot { get; set; } = "";
    public DateTimeOffset WindowStart { get; set; }
    public DateTimeOffset WindowEnd { get; set; }
    public decimal ScheduledQuantity { get; set; }
    public decimal DeliveredQuantity { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public string Slump { get; set; } = "";
    public string PlacementMethod { get; set; } = "Direct";
    public string PumpType { get; set; } = "";
    public decimal PumpQuantity { get; set; }
    public string CustomerEngineer { get; set; } = "";
    public string Coordinator { get; set; } = "";
    public string SpecialInstructions { get; set; } = "";
    public string Status { get; set; } = "Scheduled";
    public string? ClosureReason { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; } = 1;
}
