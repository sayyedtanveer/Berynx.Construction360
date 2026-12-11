namespace Berynx.Domain.Delivery.Policies;

public static class TripPlanningPolicy
{
    public static IReadOnlyList<decimal> SuggestTripLoads(decimal quantity, decimal vehicleCapacity)
    {
        if (quantity <= 0 || vehicleCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity and capacity must be positive.");
        var result = new List<decimal>();
        var remaining = quantity;
        while (remaining > 0)
        {
            var load = Math.Min(remaining, vehicleCapacity);
            result.Add(decimal.Round(load, 3, MidpointRounding.AwayFromZero));
            remaining = decimal.Round(remaining - load, 3, MidpointRounding.AwayFromZero);
        }
        return result;
    }

    public static void ValidateAssignment(
        DateTimeOffset tripStart, DateTimeOffset tripEnd,
        IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> existingAssignments)
    {
        if (tripEnd <= tripStart)
            throw new InvalidOperationException("Trip end must follow trip start.");
        if (existingAssignments.Any(x => tripStart < x.End && tripEnd > x.Start))
            throw new InvalidOperationException("The vehicle or driver is already assigned to an overlapping trip.");
    }

    public static void ValidateDeliveredQuantity(
        decimal ordered, decimal alreadyDelivered, decimal tripDelivered, decimal tolerancePercent)
    {
        if (ordered <= 0 || alreadyDelivered < 0 || tripDelivered < 0 ||
            tolerancePercent is < 0 or > 100)
            throw new ArgumentOutOfRangeException(nameof(tripDelivered));
        var maximum = decimal.Round(ordered * (1m + tolerancePercent / 100m), 3,
            MidpointRounding.AwayFromZero);
        if (alreadyDelivered + tripDelivered > maximum)
            throw new InvalidOperationException("Delivered quantity exceeds the order and configured tolerance.");
    }
}
