using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06SalesOrderLine : ITenantOwned
{
    public decimal PendingValue() => OrderedQuantity <= 0 ? 0m :
        decimal.Round(Total * Math.Max(0m, OrderedQuantity - DeliveredQuantity) / OrderedQuantity, 2, MidpointRounding.AwayFromZero);

    public Guid TenantId { get; set; }
    public Guid LineId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid? SourceQuotationLineId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public string ProductCategorySnapshot { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal OrderedQuantity { get; set; }
    public decimal Rate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
    public decimal DeliveredQuantity { get; set; }
    public decimal InvoicedQuantity { get; set; }
    public decimal PaidAmount { get; set; }
}
