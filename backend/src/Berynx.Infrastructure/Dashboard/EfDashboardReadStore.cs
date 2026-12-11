using Berynx.Application.Dashboard;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Expenses;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Dashboard;

public sealed class EfDashboardReadStore(BerynxDbContext db) : IDashboardReadStore
{
    public async Task<object> GetHomeAsync(
        Guid actorUserId,
        DateOnly start,
        DateOnly end,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes,
        CancellationToken ct)
    {
        var allBranches = scopes.Any(x => x.ScopeType == "All");
        var ownScope = scopes.Any(x => x.ScopeType == "Own");
        var branchIds = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        var costAllBranches = costScopes.Any(x => x.ScopeType == "All");
        var costOwn = costScopes.Any(x => x.ScopeType == "Own");
        var costBranchIds = costScopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        var costAccess = costAllBranches ||
                         costOwn && ownScope ||
                         (allBranches || branchIds.Intersect(costBranchIds).Any()) &&
                         (costBranchIds.Length > 0);

        var orders = db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => x.OrderDate >= start && x.OrderDate <= end);
        if (!allBranches) orders = orders.Where(x =>
            x.BranchId.HasValue && branchIds.Contains(x.BranchId.Value) ||
            ownScope && x.SalesOwnerUserId == actorUserId);
        var orderRows = await orders.Select(x => new { x.Status, x.Total }).ToListAsync(ct);

        var invoices = db.Set<M10Invoice>().AsNoTracking()
            .Where(x => x.InvoiceDate >= start && x.InvoiceDate <= end);
        if (!allBranches) invoices = invoices.Where(x =>
            branchIds.Contains(x.BranchId) || ownScope && x.CreatedByUserId == actorUserId);
        var invoiceRows = await invoices.Select(x => new
        {
            x.InvoiceId, x.Status, x.BranchId, x.TotalAmount
        }).ToListAsync(ct);

        var invoiceIds = invoiceRows.Where(x => x.Status == "Posted").Select(x => x.InvoiceId).ToArray();
        var postedAllocations = await (
            from allocation in db.Set<M11ReceiptAllocation>().AsNoTracking()
            join receipt in db.Set<M11Receipt>().AsNoTracking()
                on new { allocation.TenantId, allocation.ReceiptId } equals new { receipt.TenantId, receipt.ReceiptId }
            where invoiceIds.Contains(allocation.InvoiceId) && receipt.Status == "Posted"
            select allocation.Amount).SumAsync(ct);

        var trips = db.Set<M08Trip>().AsNoTracking()
            .Where(x => x.CreatedAt >= new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) &&
                        x.CreatedAt < new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
        if (!allBranches) trips = trips.Where(x =>
            branchIds.Contains(x.BranchId) || ownScope && x.CreatedByUserId == actorUserId);
        var tripRows = await trips.Select(x => new { x.Status, x.PlannedQuantity, x.DeliveredQuantity }).ToListAsync(ct);

        var challans = db.Set<M09DeliveryChallan>().AsNoTracking()
            .Where(x => x.ChallanDate >= start && x.ChallanDate <= end);
        if (!allBranches) challans = challans.Where(x =>
            branchIds.Contains(x.BranchId) || ownScope && x.CreatedByUserId == actorUserId);
        var unbilledChallans = await challans.CountAsync(x => x.InvoiceId == null, ct);

        var expenses = db.Set<M14Expense>().AsNoTracking()
            .Where(x => x.ExpenseDate >= start && x.ExpenseDate <= end && x.Status == "Posted");
        if (!allBranches) expenses = expenses.Where(x =>
            branchIds.Contains(x.BranchId) || ownScope && x.CreatedByUserId == actorUserId);
        if (!costAllBranches) expenses = expenses.Where(x =>
            costBranchIds.Contains(x.BranchId) || costOwn && x.CreatedByUserId == actorUserId);
        var expenseTotal = costAccess ? await expenses.SumAsync(x => (decimal?)x.Amount, ct) ?? 0m : (decimal?)null;

        var pendingApprovals = db.Set<M02ApprovalRequest>().AsNoTracking()
            .Where(x => x.Status == "Pending" && x.CreatedAt >= new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) &&
                        x.CreatedAt < new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
        if (!allBranches) pendingApprovals = pendingApprovals.Where(x =>
            x.BranchId.HasValue && branchIds.Contains(x.BranchId.Value) ||
            ownScope && x.RequesterUserId == actorUserId);
        var approvalCount = await pendingApprovals.CountAsync(ct);

        var postedInvoices = invoiceRows.Where(x => x.Status == "Posted").ToArray();
        var invoiceTotal = postedInvoices.Sum(x => x.TotalAmount);
        var tripStatuses = tripRows.GroupBy(x => x.Status)
            .ToDictionary(x => x.Key, x => x.Count());
        var unpostedInvoices = invoiceRows.Count(x => x.Status == "Draft");
        var unallocatedReceipts = await db.Set<M11Receipt>().AsNoTracking()
            .Where(x => x.Status == "Draft" && x.ReceiptDate >= start && x.ReceiptDate <= end &&
                        (allBranches || branchIds.Contains(x.BranchId) || ownScope && x.CreatedByUserId == actorUserId))
            .CountAsync(ct);

        return new
        {
            period = new { from = start, to = end },
            lastRefreshedAt = DateTimeOffset.UtcNow,
            sales = new
            {
                orders = orderRows.Count(x => x.Status is not ("Cancelled" or "Draft")),
                orderValue = orderRows.Where(x => x.Status is not ("Cancelled" or "Draft")).Sum(x => x.Total)
            },
            invoices = new
            {
                postedCount = postedInvoices.Length,
                postedValue = invoiceTotal,
                pendingPostCount = unpostedInvoices,
                allocatedReceipts = postedAllocations,
                outstandingEstimate = Math.Max(0m, invoiceTotal - postedAllocations)
            },
            operations = new
            {
                trips = tripRows.Count,
                byStatus = tripStatuses,
                plannedQuantity = tripRows.Sum(x => x.PlannedQuantity),
                deliveredQuantity = tripRows.Sum(x => x.DeliveredQuantity),
                unbilledChallans
            },
            expenses = new { postedValue = expenseTotal, costVisible = costAccess },
            attention = new { pendingApprovals = approvalCount, pendingInvoicePost = unpostedInvoices, receiptsToAllocate = unallocatedReceipts },
            unavailable = new[]
            {
                "Cash and bank balances: M12 cash/bank reconciliation is not implemented.",
                "Supplier due dates and posted balances are available from linked M07 supplier invoices.",
                "Full contribution is unknown where direct costs remain unattributed.",
                "Trends, user card preferences and notification urgency ranking are not implemented."
            }
        };
    }
}
