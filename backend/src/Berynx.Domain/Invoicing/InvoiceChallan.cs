using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Invoicing;

public sealed class M10InvoiceChallan : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid InvoiceChallanId { get; set; }
    public Guid InvoiceId { get; set; }
    public Guid ChallanId { get; set; }
    public decimal Quantity { get; set; }
    public decimal DeliveredValueSnapshot { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }
}
