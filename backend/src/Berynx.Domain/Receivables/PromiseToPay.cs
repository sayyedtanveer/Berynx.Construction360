using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Receivables;

public sealed class M11PromiseToPay : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PromiseId { get; set; }
    public Guid CustomerPartyId { get; set; }
    public Guid BranchId { get; set; }
    public Guid? InvoiceId { get; set; }
    public DateOnly PromiseDate { get; set; }
    public decimal Amount { get; set; }
    public string Outcome { get; set; } = "Open";
    public string Notes { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
