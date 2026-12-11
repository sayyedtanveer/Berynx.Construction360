namespace Berynx.Domain.Invoicing.Policies;

public static class InvoiceCancellationPolicy
{
    public static void RequirePostableInvoice(string status, string invoiceType, bool disputeHold,
        decimal total, decimal taxable, decimal cgst, decimal sgst, decimal igst, decimal tcs)
    {
        if (status != "Draft") throw new InvalidOperationException("Only a draft invoice can be posted.");
        if (invoiceType is not ("Tax invoice" or "Bill of supply"))
            throw new InvalidOperationException("Invoice type is unresolved; configure branch GST registration treatment.");
        if (disputeHold) throw new InvalidOperationException("An invoice on dispute hold cannot be posted.");
        if (total <= 0 || taxable < 0 || cgst < 0 || sgst < 0 || igst < 0 || tcs < 0)
            throw new InvalidOperationException("Invoice amounts are not valid for posting.");
        if (invoiceType == "Bill of supply" && (cgst != 0 || sgst != 0 || igst != 0))
            throw new InvalidOperationException("A bill of supply cannot post output GST.");
    }

    public static void RequireCancellablePostedInvoice(
        string status, bool hasVoucher, bool hasReceiptAllocations, bool hasIrn, bool irnCancelledOnPortal = false)
    {
        if (status != "Posted" || !hasVoucher)
            throw new InvalidOperationException("Only a posted invoice with its accounting voucher can be cancelled.");
        if (hasReceiptAllocations)
            throw new InvalidOperationException("Unallocate receipts before cancelling this invoice.");
        if (hasIrn && !irnCancelledOnPortal)
            throw new InvalidOperationException("This invoice has an IRN. Complete and record portal cancellation before cancelling it here.");
    }

    public static void RequireIrnCancellableOnPortal(
        string status, string? irn, DateTimeOffset? ackAt, DateTimeOffset? irnCancelledAt,
        int cancellationWindowHours, DateTimeOffset now, string? reason)
    {
        if (status != "Posted")
            throw new InvalidOperationException("Only a posted invoice can record portal IRN cancellation.");
        if (string.IsNullOrWhiteSpace(irn) || ackAt is null)
            throw new InvalidOperationException("This invoice does not have a recorded IRN and acknowledgement timestamp.");
        if (irnCancelledAt is not null)
            throw new InvalidOperationException("Portal IRN cancellation is already recorded for this invoice.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
            throw new InvalidOperationException("A portal IRN cancellation reason of 1–1000 characters is required.");
        if (cancellationWindowHours <= 0 || now > ackAt.Value.AddHours(cancellationWindowHours))
            throw new InvalidOperationException("The IRN portal cancellation window has expired; issue a credit note instead.");
    }
}
