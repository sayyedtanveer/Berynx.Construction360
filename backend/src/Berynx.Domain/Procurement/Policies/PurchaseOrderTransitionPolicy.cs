namespace Berynx.Domain.Procurement.Policies;

public static class PurchaseOrderTransitionPolicy
{
    private static readonly IReadOnlyDictionary<string, string[]> PurchaseOrderTransitions =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Draft"] = ["Pending approval", "Approved", "Cancelled"],
            ["Pending approval"] = ["Approved", "Draft", "Cancelled"],
            ["Approved"] = ["Sent", "Partially received", "Received", "Closed", "Cancelled"],
            ["Sent"] = ["Partially received", "Received", "Closed", "Cancelled"],
            ["Partially received"] = ["Received", "Closed"],
            ["Received"] = ["Closed"],
            ["Closed"] = [],
            ["Cancelled"] = []
        };

    public static bool CanTransitionPurchaseOrder(string from, string to) =>
        PurchaseOrderTransitions.TryGetValue(from, out var allowed) &&
        allowed.Contains(to, StringComparer.Ordinal);

    public static void RequirePurchaseOrderTransition(string from, string to)
    {
        if (!CanTransitionPurchaseOrder(from, to))
            throw new InvalidOperationException($"Purchase order transition '{from}' → '{to}' is not allowed.");
    }
}
