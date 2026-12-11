using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;

namespace Berynx.Domain.Invoicing.Policies;

public static class InvoiceBillingPolicy
{
    public static bool IsValidBillingMode(string? mode) =>
        mode is "PerChallan" or "Daily" or "PerOrder" or "Monthly";

    public static string ResolveBillingMode(
        string? configuredMode, string? requestedOverride, string? overrideReason)
    {
        if (!IsValidBillingMode(configuredMode))
            throw new InvalidOperationException("Configure a customer billing mode in M03 before creating an invoice.");

        if (string.IsNullOrWhiteSpace(requestedOverride))
            return configuredMode!;

        var mode = requestedOverride.Trim();
        if (!IsValidBillingMode(mode))
            throw new InvalidOperationException("Choose a supported invoice billing mode.");
        if (!string.Equals(mode, configuredMode, StringComparison.Ordinal) &&
            string.IsNullOrWhiteSpace(overrideReason))
            throw new InvalidOperationException("A reason is required when overriding the customer's billing mode.");
        if (overrideReason is { Length: > 1000 })
            throw new InvalidOperationException("Billing-mode override reason cannot exceed 1000 characters.");
        return mode;
    }

    public static void ValidateBillingGrouping(
        string mode, IReadOnlyCollection<(Guid SalesOrderId, DateOnly ChallanDate)> challans)
    {
        if (!IsValidBillingMode(mode) || challans.Count == 0)
            throw new InvalidOperationException("A valid billing mode and at least one challan are required.");

        var sameOrder = challans.Select(x => x.SalesOrderId).Distinct().Count() == 1;
        var sameDay = challans.Select(x => x.ChallanDate).Distinct().Count() == 1;
        var sameMonth = challans.Select(x => (x.ChallanDate.Year, x.ChallanDate.Month)).Distinct().Count() == 1;
        var valid = mode switch
        {
            "PerChallan" => challans.Count == 1,
            "Daily" => sameDay,
            "PerOrder" => sameOrder,
            "Monthly" => sameMonth,
            _ => false
        };
        if (!valid)
            throw new InvalidOperationException($"Selected challans do not match the {mode} billing group.");
    }

    public static bool IsInvoiceEligible(M09DeliveryChallan challan, M08Trip trip, Guid? invoiceId = null) =>
        challan.TripId == trip.TripId && challan.Status == "Delivered" &&
        challan.EvidenceState == "Verified" &&
        (challan.InvoiceId is null || invoiceId is not null && challan.InvoiceId == invoiceId) &&
        challan.ReceiverVerifiedAt is not null && challan.ReceiverVerifiedAt == trip.ReceiverVerifiedAt &&
        challan.ReceiverName == trip.ReceiverName &&
        challan.SignatureReference == trip.SignatureReference && challan.PhotoReference == trip.PhotoReference &&
        !string.IsNullOrWhiteSpace(challan.ReceiverName) &&
        (!string.IsNullOrWhiteSpace(challan.SignatureReference) || !string.IsNullOrWhiteSpace(challan.PhotoReference)) &&
        M08Rules.IsReceiverVerified(trip);

    public static void RequireInvoiceableChallan(string status, bool receiverVerified)
    {
        if (status != "Delivered" || !receiverVerified)
            throw new InvalidOperationException("Only receiver-verified Delivered challans are invoiceable.");
    }

    public static void ValidateDeliveredQuantity(decimal delivered, decimal alreadyInvoiced, decimal requested)
    {
        if (delivered < 0 || alreadyInvoiced < 0 || requested <= 0 ||
            alreadyInvoiced + requested > delivered)
            throw new InvalidOperationException("Invoice quantity cannot exceed unbilled delivered quantity.");
    }
}
