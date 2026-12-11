namespace Berynx.Domain.Procurement.Policies;

public static class GoodsReceiptTolerancePolicy
{
    public static decimal MaximumReceiptQuantity(decimal orderedQuantity, decimal tolerancePercent)
    {
        if (orderedQuantity <= 0 || tolerancePercent < 0 || tolerancePercent > 100)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity));
        return decimal.Round(orderedQuantity * (1m + tolerancePercent / 100m), 3,
            MidpointRounding.AwayFromZero);
    }

    public static void ValidateReceiptQuantity(decimal orderedQuantity, decimal alreadyReceived,
        decimal receiptQuantity, decimal tolerancePercent)
    {
        if (alreadyReceived < 0 || receiptQuantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(receiptQuantity));
        if (alreadyReceived + receiptQuantity > MaximumReceiptQuantity(orderedQuantity, tolerancePercent))
            throw new InvalidOperationException("Goods receipt exceeds the approved purchase-order tolerance.");
    }
}
