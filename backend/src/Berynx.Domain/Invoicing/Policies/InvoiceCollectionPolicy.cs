namespace Berynx.Domain.Invoicing.Policies;

public static class InvoiceCollectionPolicy
{
    public static decimal Outstanding(decimal totalAmount, decimal amountPaid)
    {
        if (totalAmount < 0 || amountPaid < 0)
            throw new InvalidOperationException("Invoice totals and posted allocations cannot be negative.");
        return Math.Max(0m, totalAmount - amountPaid);
    }

    public static string CollectionStatus(
        string invoiceStatus, DateOnly? dueDate, decimal totalAmount, decimal amountPaid, DateOnly today)
    {
        if (invoiceStatus != "Posted") return invoiceStatus;
        if (Outstanding(totalAmount, amountPaid) == 0) return "Paid";
        return dueDate is { } due && due < today ? "Overdue" : "Open";
    }
}
