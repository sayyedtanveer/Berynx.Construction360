using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07SupplierPaymentAllocation : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid AllocationId { get; set; }
    public Guid SupplierPaymentId { get; set; }
    public Guid? SupplierInvoiceId { get; set; }
    public decimal Amount { get; set; }
}
