using Berynx.Domain.SalesOrders.Policies;

namespace Berynx.Domain.SalesOrders;

public static class M06Rules
{
    public static bool CanTransition(string from, string to) =>
        SalesOrderTransitionPolicy.CanTransition(from, to);

    public static void RequireTransition(string from, string to) =>
        SalesOrderTransitionPolicy.RequireTransition(from, to);

    public static decimal MaximumScheduleQuantity(decimal orderedQuantity, decimal tolerancePercent) =>
        ScheduleTolerancePolicy.MaximumScheduleQuantity(orderedQuantity, tolerancePercent);

    public static void ValidateScheduleTotal(decimal orderedQuantity, decimal scheduledQuantity,
        decimal tolerancePercent) =>
        ScheduleTolerancePolicy.ValidateScheduleTotal(orderedQuantity, scheduledQuantity, tolerancePercent);
}
