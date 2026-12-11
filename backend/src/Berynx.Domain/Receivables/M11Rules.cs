using Berynx.Domain.Receivables.Policies;

namespace Berynx.Domain.Receivables;

public sealed record M11InvoiceBalance(Guid InvoiceId, DateOnly InvoiceDate, decimal Outstanding);
public sealed record M11Allocation(Guid InvoiceId, decimal Amount);

public static class M11Rules
{
    public static bool CanAccessBranch(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid branchId)
        => scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == branchId);

    public static bool ValidWriteOff(decimal amount, string? reason)
        => amount > 0 && amount < 10000000000000000m && decimal.Round(amount, 2) == amount &&
           !string.IsNullOrWhiteSpace(reason) && reason.Length <= 1000;

    public static (IReadOnlyList<M11Allocation> Allocations, decimal Advance) AutoAllocateOldestFirst(
        IEnumerable<M11InvoiceBalance> invoiceBalances, decimal receiptAmount) =>
        ReceiptAllocationPolicy.AutoAllocateOldestFirst(invoiceBalances, receiptAmount);

    public static decimal ValidateAndGetAdvance(decimal receiptAmount, IEnumerable<decimal> allocationAmounts) =>
        ReceiptAllocationPolicy.ValidateAndGetAdvance(receiptAmount, allocationAmounts);

    public static void RequirePostableReceipt(string paymentMethod, decimal amount, decimal tds,
        decimal bankCharges, decimal allocated, decimal advance) =>
        ReceiptAllocationPolicy.RequirePostableReceipt(paymentMethod, amount, tds, bankCharges, allocated, advance);

    public static void RequirePostedInvoice(string status, decimal outstanding, decimal allocation) =>
        ReceiptAllocationPolicy.RequirePostedInvoice(status, outstanding, allocation);

    public static void RequireCancellableReceipt(
        string status, bool hasVoucher, decimal advanceRefundedAmount, string? reason) =>
        ReceiptAllocationPolicy.RequireCancellableReceipt(status, hasVoucher, advanceRefundedAmount, reason);

    public static void RequireValidChequeAction(
        string paymentMethod, string status, string? chequeStatus, string action, string? reason) =>
        ChequeLifecyclePolicy.RequireValidChequeAction(paymentMethod, status, chequeStatus, action, reason);

    public static void RequireValidAdvanceRefund(
        string status, decimal advanceAmount, decimal advanceRefundedAmount,
        decimal requestedRefund, string refundMethod, string? reason) =>
        AdvanceRefundPolicy.RequireValidAdvanceRefund(status, advanceAmount, advanceRefundedAmount, requestedRefund, refundMethod, reason);

    public static (decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal RoundOff, decimal Total)
        CalculateNoteAmounts(decimal taxableAmount, decimal taxPercent, string taxTreatment) =>
        CreditDebitNotePolicy.CalculateNoteAmounts(taxableAmount, taxPercent, taxTreatment);

    public static void RequireValidNoteDraft(
        string noteType, string reasonCategory, string? reason, Guid? invoiceId,
        decimal taxableAmount, decimal taxPercent) =>
        CreditDebitNotePolicy.RequireValidNoteDraft(noteType, reasonCategory, reason, invoiceId, taxableAmount, taxPercent);
}
