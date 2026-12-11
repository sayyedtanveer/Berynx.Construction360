using Berynx.Domain.Procurement.Policies;

namespace Berynx.Domain.Procurement;

public static class M07Rules
{
    public static bool CanTransitionPurchaseOrder(string from, string to) =>
        PurchaseOrderTransitionPolicy.CanTransitionPurchaseOrder(from, to);

    public static void RequirePurchaseOrderTransition(string from, string to) =>
        PurchaseOrderTransitionPolicy.RequirePurchaseOrderTransition(from, to);

    public static decimal MaximumReceiptQuantity(decimal orderedQuantity, decimal tolerancePercent) =>
        GoodsReceiptTolerancePolicy.MaximumReceiptQuantity(orderedQuantity, tolerancePercent);

    public static void ValidateReceiptQuantity(decimal orderedQuantity, decimal alreadyReceived,
        decimal receiptQuantity, decimal tolerancePercent) =>
        GoodsReceiptTolerancePolicy.ValidateReceiptQuantity(orderedQuantity, alreadyReceived, receiptQuantity, tolerancePercent);

    public static decimal TdsAmount(decimal taxableAmount, decimal ratePercent) =>
        SupplierSettlementPolicy.TdsAmount(taxableAmount, ratePercent);

    public static decimal NetSupplierPayment(decimal grossAmount, decimal tdsAmount, decimal bankCharges) =>
        SupplierSettlementPolicy.NetSupplierPayment(grossAmount, tdsAmount, bankCharges);

    public static void ValidatePaymentAllocations(decimal grossAmount, decimal tdsAmount,
        decimal bankCharges, IEnumerable<decimal> allocations) =>
        SupplierSettlementPolicy.ValidatePaymentAllocations(grossAmount, tdsAmount, bankCharges, allocations);

    public static void ValidateInvoiceQuantity(decimal invoiceQuantity, decimal receivedQuantity,
        decimal tolerancePercent) =>
        SupplierSettlementPolicy.ValidateInvoiceQuantity(invoiceQuantity, receivedQuantity, tolerancePercent);
}
