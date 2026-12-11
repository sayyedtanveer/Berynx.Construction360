using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06SalesOrderCharge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ChargeId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid? SourceQuotationChargeId { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal TaxRatePercent { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
    public string TaxSnapshotJson { get; set; } = "{}";
}
