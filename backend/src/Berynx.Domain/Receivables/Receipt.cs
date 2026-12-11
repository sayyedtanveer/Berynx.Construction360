using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Receivables;

public sealed class M11Receipt : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ReceiptId { get; set; }
    public Guid CustomerPartyId { get; set; }
    public Guid BranchId { get; set; }
    public string Number { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    public string Status { get; set; } = "Draft";
    public string PaymentMethod { get; set; } = "";
    public string? ChequeStatus { get; set; }
    public DateTimeOffset? ChequeDepositedAt { get; set; }
    public DateTimeOffset? ChequeClearedAt { get; set; }
    public DateTimeOffset? ChequeBouncedAt { get; set; }
    public string ReferenceNumber { get; set; } = "";
    public Guid? DepositAccountId { get; set; }
    public decimal Amount { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal BankCharges { get; set; }
    public decimal AllocatedAmount { get; set; }
    public decimal AdvanceAmount { get; set; }
    public decimal AdvanceRefundedAmount { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    // Bank reconciliation (BR-M11-11)
    public bool IsReconciled { get; set; }
    public DateOnly? BankDate { get; set; }
    public string? BankReference { get; set; }
    // Write-off (BR-M11-08)
    public Guid? WriteOffApprovalId { get; set; }
    public Guid? WriteOffInvoiceId { get; set; }
    public Guid? WriteOffVoucherId { get; set; }
    public decimal? WrittenOffAmount { get; set; }
    public string? WriteOffReason { get; set; }
    public DateTimeOffset? WriteOffAt { get; set; }
    public Guid? WriteOffByUserId { get; set; }
    public string Notes { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public long Version { get; set; } = 1;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public Guid? PostedByUserId { get; set; }
    public Guid? VoucherId { get; set; }
}
