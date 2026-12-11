namespace Berynx.Domain.SalesOrders.Policies;

public static class ScheduleTolerancePolicy
{
    public static decimal MaximumScheduleQuantity(decimal orderedQuantity, decimal tolerancePercent)
    {
        if (orderedQuantity <= 0 || tolerancePercent < 0)
            throw new ArgumentOutOfRangeException(nameof(orderedQuantity));
        return decimal.Round(orderedQuantity * (1m + tolerancePercent / 100m), 3,
            MidpointRounding.AwayFromZero);
    }

    public static void ValidateScheduleTotal(decimal orderedQuantity, decimal scheduledQuantity,
        decimal tolerancePercent)
    {
        if (scheduledQuantity < 0 ||
            scheduledQuantity > MaximumScheduleQuantity(orderedQuantity, tolerancePercent))
            throw new InvalidOperationException("Scheduled quantity exceeds the configured order tolerance.");
    }
}
