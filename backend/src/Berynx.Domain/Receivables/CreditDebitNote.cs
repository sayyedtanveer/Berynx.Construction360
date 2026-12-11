using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Receivables;

public sealed class M11Note : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid NoteId { get; set; }
    public Guid BranchId { get; set; }
    public Guid CustomerPartyId { get; set; }
    public Guid? InvoiceId { get; set; }
    public string NoteType { get; set; } = "CreditNote";
    public string Number { get; set; } = "";
    public DateOnly NoteDate { get; set; }
    public string Status { get; set; } = "Draft";
    public string ReasonCategory { get; set; } = "";
    public string Reason { get; set; } = "";
    public string TaxTreatment { get; set; } = "CGST+SGST";
    public decimal TaxableAmount { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal CgstAmount { get; set; }
    public decimal SgstAmount { get; set; }
    public decimal IgstAmount { get; set; }
    public decimal RoundOffAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid? VoucherId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public long Version { get; set; } = 1;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public Guid? PostedByUserId { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
}
