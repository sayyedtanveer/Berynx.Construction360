namespace Berynx.Domain.SalesOrders.Policies;

public static class SalesOrderTransitionPolicy
{
    private static readonly IReadOnlyDictionary<string, string[]> Transitions =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Draft"] = ["Pending approval", "Confirmed", "Cancelled"],
            ["Pending approval"] = ["Confirmed", "Draft", "Cancelled"],
            ["Confirmed"] = ["In fulfilment", "Completed", "On hold", "Cancelled", "Short-closed"],
            ["In fulfilment"] = ["Completed", "On hold", "Cancelled", "Short-closed"],
            ["On hold"] = ["Confirmed", "In fulfilment", "Cancelled", "Short-closed"],
            ["Completed"] = [],
            ["Short-closed"] = ["Confirmed"],
            ["Cancelled"] = []
        };

    public static bool CanTransition(string from, string to) =>
        Transitions.TryGetValue(from, out var allowed) && allowed.Contains(to, StringComparer.Ordinal);

    public static void RequireTransition(string from, string to)
    {
        if (!CanTransition(from, to))
            throw new InvalidOperationException($"Sales order transition '{from}' → '{to}' is not allowed.");
    }
}
