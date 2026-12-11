using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07PurchaseOrderLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid? SourceSalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductCodeSnapshot { get; set; } = "";
    public string ProductNameSnapshot { get; set; } = "";
    public string ProductCategorySnapshot { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public bool Traceable { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal Rate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
}
