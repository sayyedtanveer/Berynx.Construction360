using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Invoicing;

public sealed class M10InvoiceLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid InvoiceLineId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid SalesOrderLineId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public string HsnCodeSnapshot { get; set; } = "";
    public string UnitCodeSnapshot { get; set; } = "";
    public string ChallanReferencesJson { get; set; } = "[]";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
}
