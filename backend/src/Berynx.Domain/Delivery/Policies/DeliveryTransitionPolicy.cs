namespace Berynx.Domain.Delivery.Policies;

public static class DeliveryTransitionPolicy
{
    private static readonly IReadOnlyDictionary<string, string[]> TripTransitions =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Planned"] = ["Loading", "Cancelled", "Breakdown"],
            ["Loading"] = ["Dispatched", "Cancelled", "Breakdown"],
            ["Dispatched"] = ["At site", "Cancelled", "Breakdown"],
            ["At site"] = ["Unloading", "Returned", "Rejected", "Breakdown"],
            ["Unloading"] = ["Completed", "Returned", "Rejected", "Breakdown"],
            ["Breakdown"] = ["Cancelled"],
            ["Completed"] = [],
            ["Rejected"] = [],
            ["Returned"] = [],
            ["Cancelled"] = []
        };

    private static readonly IReadOnlyDictionary<string, string[]> PourTransitions =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Scheduled"] = ["In progress", "Postponed", "Cancelled"],
            ["In progress"] = ["Completed", "Postponed", "Cancelled"],
            ["Postponed"] = ["Scheduled", "Cancelled"],
            ["Completed"] = [],
            ["Cancelled"] = []
        };

    public static bool CanTransitionTrip(string from, string to) =>
        TripTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to, StringComparer.Ordinal);

    public static void RequireTripTransition(string from, string to)
    {
        if (!CanTransitionTrip(from, to))
            throw new InvalidOperationException($"Trip transition '{from}' → '{to}' is not allowed.");
    }

    public static bool CanTransitionPour(string from, string to) =>
        PourTransitions.TryGetValue(from, out var allowed) && allowed.Contains(to, StringComparer.Ordinal);

    public static void RequirePourTransition(string from, string to)
    {
        if (!CanTransitionPour(from, to))
            throw new InvalidOperationException($"Pour transition '{from}' → '{to}' is not allowed.");
    }

    public static void ValidateTimestampSequence(M08Trip trip, string target, DateTimeOffset at)
    {
        if (trip.LoadedAt is { } loaded && at < loaded ||
            trip.DispatchedAt is { } dispatched && at < dispatched ||
            trip.ArrivedAt is { } arrived && at < arrived ||
            trip.UnloadingStartedAt is { } unloading && at < unloading ||
            trip.CompletedAt is { } completed && at < completed)
            throw new InvalidOperationException("Trip timestamps must remain in chronological order.");

        var previous = target switch
        {
            "Loaded" => (DateTimeOffset?)null,
            "Dispatched" => trip.LoadedAt,
            "At site" => trip.DispatchedAt,
            "Unloading" => trip.ArrivedAt,
            "Completed" => trip.UnloadingStartedAt,
            _ => at
        };
        if (target != "Loaded" && previous is null)
            throw new InvalidOperationException($"The {target} timestamp requires the preceding trip event.");
        if (previous is { } prior && at < prior)
            throw new InvalidOperationException("Trip timestamps must follow the lifecycle order.");
    }
}
