using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07SupplierInvoiceLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid InvoiceLineId { get; set; }
    public Guid SupplierInvoiceId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? PurchaseOrderLineId { get; set; }
    public Guid? GoodsReceiptLineId { get; set; }
    public string Description { get; set; } = "";
    public string HsnCode { get; set; } = "";
    public string UnitCode { get; set; } = "";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public bool ItcEligible { get; set; }
    public bool ReverseCharge { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
}
