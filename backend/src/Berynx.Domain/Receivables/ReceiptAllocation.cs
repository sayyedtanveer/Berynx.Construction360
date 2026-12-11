using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Receivables;

public sealed class M11ReceiptAllocation : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid AllocationId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid InvoiceId { get; set; }
    public decimal Amount { get; set; }
}
