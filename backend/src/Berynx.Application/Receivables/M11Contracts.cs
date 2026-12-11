namespace Berynx.Application.Receivables;

public sealed record M11AllocationWrite(Guid InvoiceId, decimal Amount);
public sealed record M11ReceiptDraftRequest(
    Guid CustomerPartyId, Guid BranchId, DateOnly ReceiptDate,
    string PaymentMethod, string? ReferenceNumber, decimal Amount,
    decimal TdsAmount, decimal BankCharges, string? Notes,
    string IdempotencyKey, M11AllocationWrite[] Allocations);

public sealed record M11PromiseWrite(
    Guid CustomerPartyId, Guid BranchId, Guid? InvoiceId,
    DateOnly PromiseDate, decimal Amount, string? Notes);

public sealed record M11ReceiptPostRequest(long Version, string Reason);

public sealed record M11ReceiptCancelRequest(long Version, string Reason);

public sealed record M11ChequeActionRequest(long Version, string Action, string? Reason = null, decimal BounceChargeAmount = 0m);

public sealed record M11AdvanceRefundRequest(long Version, decimal Amount, string RefundMethod, DateOnly RefundDate, string Reason, string IdempotencyKey);

public sealed record M11NoteDraftRequest(
    string NoteType, Guid BranchId, Guid CustomerPartyId, Guid? InvoiceId,
    DateOnly NoteDate, string ReasonCategory, string Reason,
    decimal TaxableAmount, decimal TaxPercent, string? TaxTreatmentOverride,
    string IdempotencyKey);

public sealed record M11NoteActionRequest(long Version, string Reason);

public sealed record M11ReceiptRecord(
    string Number, DateOnly ReceiptDate, string Status, string PaymentMethod, string? ChequeStatus,
    decimal Amount, decimal AllocatedAmount, decimal AdvanceAmount, decimal AdvanceRefundedAmount,
    string? CancellationReason);

public sealed record M11NoteRecord(
    string NoteType, string Number, DateOnly NoteDate, string Status, string Reason, decimal TaxableAmount,
    decimal CgstAmount, decimal SgstAmount, decimal IgstAmount, decimal RoundOffAmount, decimal TotalAmount,
    string? CancellationReason);

// Bank reconciliation (BR-M11-11)
public sealed record M11ReconcileReceiptRequest(long Version, DateOnly BankDate, string? BankReference);

// Write-off approval (BR-M11-08)
public sealed record M11WriteOffRequest(long Version, decimal Amount, string Reason, Guid? InvoiceId = null);
