namespace Berynx.Domain.Receivables.Policies;

public static class AdvanceRefundPolicy
{
    public static void RequireValidAdvanceRefund(
        string status, decimal advanceAmount, decimal advanceRefundedAmount,
        decimal requestedRefund, string refundMethod, string? reason)
    {
        if (status != "Posted")
            throw new InvalidOperationException("Only a posted receipt can refund an unallocated advance.");
        if (refundMethod is not ("Bank transfer" or "Cash"))
            throw new InvalidOperationException("Advance refunds must use Bank transfer or Cash.");
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
            throw new InvalidOperationException("An advance refund reason of 1–1000 characters is required.");
        var available = advanceAmount - advanceRefundedAmount;
        if (requestedRefund <= 0 || requestedRefund > available)
            throw new InvalidOperationException("Refund amount must be positive and cannot exceed remaining unallocated advance.");
    }
}
