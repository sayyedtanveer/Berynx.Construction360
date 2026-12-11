using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06QuotationChargeAllocation : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid AllocationId { get; set; }
    public Guid QuotationId { get; set; }
    public Guid QuotationChargeId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid SalesOrderChargeId { get; set; }
    public decimal Amount { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
