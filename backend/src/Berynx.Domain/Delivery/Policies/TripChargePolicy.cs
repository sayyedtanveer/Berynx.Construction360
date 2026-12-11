namespace Berynx.Domain.Delivery.Policies;

public static class TripChargePolicy
{
    public static decimal PartLoadCharge(decimal loadQuantity, decimal minimumQuantity, decimal rate)
    {
        if (loadQuantity < 0 || minimumQuantity < 0 || rate < 0)
            throw new ArgumentOutOfRangeException(nameof(loadQuantity));
        return loadQuantity >= minimumQuantity ? 0m :
            decimal.Round((minimumQuantity - loadQuantity) * rate, 2, MidpointRounding.AwayFromZero);
    }

    public static decimal WaitingCharge(
        decimal waitingMinutes, decimal freeMinutes, decimal rate, string rateUnit)
    {
        if (waitingMinutes < 0 || freeMinutes < 0 || rate < 0)
            throw new ArgumentOutOfRangeException(nameof(waitingMinutes));
        var billable = Math.Max(0m, waitingMinutes - freeMinutes);
        var units = rateUnit switch
        {
            "PerMinute" => billable,
            "PerHour" => decimal.Ceiling(billable / 60m),
            _ => throw new ArgumentException("Rate unit must be PerMinute or PerHour.", nameof(rateUnit))
        };
        return decimal.Round(units * rate, 2, MidpointRounding.AwayFromZero);
    }
}
