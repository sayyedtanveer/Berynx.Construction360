using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07PurchaseOrderCharge : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ChargeId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal GstPercent { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal Total { get; set; }
}
