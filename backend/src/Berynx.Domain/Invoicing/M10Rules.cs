using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing.Policies;

namespace Berynx.Domain.Invoicing;

public static class M10Rules
{
    public static bool IsValidBillingMode(string? mode) =>
        InvoiceBillingPolicy.IsValidBillingMode(mode);

    public static string ResolveBillingMode(string? configuredMode, string? requestedOverride, string? overrideReason) =>
        InvoiceBillingPolicy.ResolveBillingMode(configuredMode, requestedOverride, overrideReason);

    public static void ValidateBillingGrouping(string mode, IReadOnlyCollection<(Guid SalesOrderId, DateOnly ChallanDate)> challans) =>
        InvoiceBillingPolicy.ValidateBillingGrouping(mode, challans);

    public static void RequireCancellablePostedInvoice(
        string status, bool hasVoucher, bool hasReceiptAllocations, bool hasIrn, bool irnCancelledOnPortal = false) =>
        InvoiceCancellationPolicy.RequireCancellablePostedInvoice(status, hasVoucher, hasReceiptAllocations, hasIrn, irnCancelledOnPortal);

    public static void RequireIrnCancellableOnPortal(
        string status, string? irn, DateTimeOffset? ackAt, DateTimeOffset? irnCancelledAt,
        int cancellationWindowHours, DateTimeOffset now, string? reason) =>
        InvoiceCancellationPolicy.RequireIrnCancellableOnPortal(status, irn, ackAt, irnCancelledAt, cancellationWindowHours, now, reason);

    public static (decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst, decimal Total) CalculateChargeAmounts(
        decimal amount, decimal taxPercent, string taxTreatment, string invoiceType, bool isWaived, string? waiverReason) =>
        InvoiceTaxPolicy.CalculateChargeAmounts(amount, taxPercent, taxTreatment, invoiceType, isWaived, waiverReason);

    public static (decimal TcsAmount, decimal TcsBase, bool Applied, bool Overridden, string Summary) CalculateTcs(
        bool tcsEnabled, decimal annualThreshold, decimal ratePercent, bool customerApplicable,
        DateOnly invoiceDate, DateOnly? exemptionValidUntil, string? exemptionReference,
        decimal priorFySales, decimal currentInvoiceValueBeforeTcs, bool? overrideApply, string? overrideReason) =>
        InvoiceTaxPolicy.CalculateTcs(
            tcsEnabled, annualThreshold, ratePercent, customerApplicable, invoiceDate,
            exemptionValidUntil, exemptionReference, priorFySales, currentInvoiceValueBeforeTcs,
            overrideApply, overrideReason);

    public static bool IsInvoiceEligible(M09DeliveryChallan challan, M08Trip trip, Guid? invoiceId = null) =>
        InvoiceBillingPolicy.IsInvoiceEligible(challan, trip, invoiceId);

    public static decimal RoundOff(decimal amount) =>
        InvoiceTaxPolicy.RoundOff(amount);

    public static decimal Outstanding(decimal totalAmount, decimal amountPaid) =>
        InvoiceCollectionPolicy.Outstanding(totalAmount, amountPaid);

    public static string CollectionStatus(
        string invoiceStatus, DateOnly? dueDate, decimal totalAmount, decimal amountPaid, DateOnly today) =>
        InvoiceCollectionPolicy.CollectionStatus(invoiceStatus, dueDate, totalAmount, amountPaid, today);

    public static void RequireInvoiceableChallan(string status, bool receiverVerified) =>
        InvoiceBillingPolicy.RequireInvoiceableChallan(status, receiverVerified);

    public static void ValidateDeliveredQuantity(decimal delivered, decimal alreadyInvoiced, decimal requested) =>
        InvoiceBillingPolicy.ValidateDeliveredQuantity(delivered, alreadyInvoiced, requested);

    public static string InvoiceType(string gstRegistrationType) =>
        InvoiceTaxPolicy.InvoiceType(gstRegistrationType);

    public static void RequirePostableInvoice(string status, string invoiceType, bool disputeHold,
        decimal total, decimal taxable, decimal cgst, decimal sgst, decimal igst, decimal tcs) =>
        InvoiceCancellationPolicy.RequirePostableInvoice(status, invoiceType, disputeHold, total, taxable, cgst, sgst, igst, tcs);

    public static string TaxTreatment(string siteState, string branchState) =>
        InvoiceTaxPolicy.TaxTreatment(siteState, branchState);
}
