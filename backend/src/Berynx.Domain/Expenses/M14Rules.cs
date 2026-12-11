using Berynx.Domain.Expenses.Policies;

namespace Berynx.Domain.Expenses;

public static class M14Rules
{
    public static bool IsCategoryType(string type) => ExpensePolicy.IsCategoryType(type);

    public static string InitialStatus(decimal amount, decimal? approvalThreshold) =>
        ExpensePolicy.InitialStatus(amount, approvalThreshold);

    public static void RequirePostable(M14Expense expense) => ExpensePolicy.RequirePostable(expense);
}
