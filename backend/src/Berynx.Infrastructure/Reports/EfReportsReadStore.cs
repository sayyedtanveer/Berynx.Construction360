using Berynx.Application.Reports;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;
using Berynx.Domain.Expenses;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Invoicing;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Receivables;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Reports;

public sealed class EfReportsReadStore(BerynxDbContext db, ITenantModuleAccess access) : IReportsReadStore
{
    public async Task<M16ReportResult?> BuildReportAsync(
        string code,
        DateOnly start,
        DateOnly end,
        Guid? branchId,
        Guid? customerId,
        Guid? siteId,
        Guid? productId,
        string? ageingBucket,
        GoodsReceivedNotBilledFilter? goodsReceivedFilter,
        Guid actorUserId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        CancellationToken ct)
    {
        if (code.Equals(ReceivableAgeing.ReportCode, StringComparison.OrdinalIgnoreCase))
        {
            var invoices = await ReceivableAgeingQuery.Build(db, end, customerId, branchId, scopes).ToArrayAsync(ct);
            return BuildReceivableAgeing(invoices, end, ageingBucket);
        }
        if (code.Equals(GoodsReceivedNotBilledFilter.ReportCode, StringComparison.OrdinalIgnoreCase))
        {
            var receiptLines = await GoodsReceivedNotBilledQuery.Build(db, end, branchId, productId, goodsReceivedFilter, scopes)
                .ToArrayAsync(ct);
            return GoodsReceivedNotBilledQuery.Report(receiptLines, end);
        }

        var allScope = scopes.Any(x => x.ScopeType == "All");
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");

        var rows = new List<IReadOnlyDictionary<string, object?>>();
        var totals = new Dictionary<string, object?>();
        var columns = new List<string>();

        if (code.Equals("R-S03", StringComparison.OrdinalIgnoreCase))
        {
            var query = from order in db.Set<M06SalesOrder>().AsNoTracking()
                        join line in db.Set<M06SalesOrderLine>().AsNoTracking()
                            on new { order.TenantId, order.SalesOrderId } equals new { line.TenantId, line.SalesOrderId }
                        where order.OrderDate >= start && order.OrderDate <= end &&
                              (order.Status == "Confirmed" || order.Status == "In Fulfilment" || order.Status == "On Hold")
                        select new { order, line };
            if (!allScope) query = query.Where(x =>
                x.order.BranchId.HasValue && branches.Contains(x.order.BranchId.Value) ||
                own && x.order.SalesOwnerUserId == actorUserId);
            if (branchId.HasValue) query = query.Where(x => x.order.BranchId == branchId);
            if (customerId.HasValue) query = query.Where(x => x.order.CustomerPartyId == customerId);
            if (siteId.HasValue) query = query.Where(x => x.order.SiteId == siteId);
            if (productId.HasValue) query = query.Where(x => x.line.ProductId == productId);
            var source = await query.OrderBy(x => x.order.Number).ThenBy(x => x.line.ProductNameSnapshot)
                .ThenBy(x => x.line.LineId)
                .Select(x => new
                {
                    x.order.SalesOrderId, x.order.Number, x.order.CustomerNameSnapshot,
                    x.order.SiteAddressSnapshot, x.order.Status,
                    x.line.ProductNameSnapshot, x.line.UnitCode, x.line.OrderedQuantity,
                    x.line.DeliveredQuantity, x.line.Total
                }).ToListAsync(ct);
            columns.AddRange(["Order", "Customer", "Site", "Status", "Product", "UOM", "Ordered", "Delivered", "Balance quantity", "Balance value"]);
            foreach (var x in source)
            {
                var remaining = Math.Max(0m, x.OrderedQuantity - x.DeliveredQuantity);
                var value = x.OrderedQuantity == 0 ? 0m : x.Total * remaining / x.OrderedQuantity;
                rows.Add(new Dictionary<string, object?>
                {
                    ["Order"] = x.Number, ["Customer"] = x.CustomerNameSnapshot, ["Site"] = x.SiteAddressSnapshot,
                    ["Status"] = x.Status, ["Product"] = x.ProductNameSnapshot, ["UOM"] = x.UnitCode,
                    ["Ordered"] = x.OrderedQuantity, ["Delivered"] = x.DeliveredQuantity,
                    ["Balance quantity"] = remaining, ["Balance value"] = decimal.Round(value, 2)
                });
            }
            totals["Balance quantity"] = source.Sum(x => Math.Max(0m, x.OrderedQuantity - x.DeliveredQuantity));
            totals["Balance value"] = rows.Sum(x => (decimal)x["Balance value"]!);
        }
        else if (code.Equals("R-D01", StringComparison.OrdinalIgnoreCase))
        {
            var query = db.Set<M08Trip>().AsNoTracking().Where(x =>
                x.CreatedAt >= new DateTimeOffset(start.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero) &&
                x.CreatedAt < new DateTimeOffset(end.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
            if (!allScope) query = query.Where(x => branches.Contains(x.BranchId) || own && x.CreatedByUserId == actorUserId);
            if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId);
            var source = await query.OrderBy(x => x.Number).ThenBy(x => x.TripId).Select(x => new
            {
                x.Number, x.Status, x.PlannedQuantity, x.DeliveredQuantity,
                x.WaitingMinutes, x.ExceptionType
            }).ToListAsync(ct);
            columns.AddRange(["Trip", "Status", "Planned quantity", "Delivered quantity", "Waiting minutes", "Exception"]);
            foreach (var x in source)
                rows.Add(new Dictionary<string, object?>
                {
                    ["Trip"] = x.Number, ["Status"] = x.Status, ["Planned quantity"] = x.PlannedQuantity,
                    ["Delivered quantity"] = x.DeliveredQuantity, ["Waiting minutes"] = x.WaitingMinutes,
                    ["Exception"] = x.ExceptionType
                });
            totals["Trips"] = source.Count;
            totals["Delivered quantity"] = source.Sum(x => x.DeliveredQuantity);
        }
        else if (code.Equals("R-D04", StringComparison.OrdinalIgnoreCase))
        {
            var query = BillableChallansQuery.Eligible(db)
                .Where(x => x.ChallanDate >= start && x.ChallanDate <= end);
            if (!allScope) query = query.Where(x => branches.Contains(x.BranchId) || own && x.CreatedByUserId == actorUserId);
            if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId);
            if (customerId.HasValue) query = query.Where(x => x.CustomerPartyId == customerId);
            var source = await query.OrderBy(x => x.ChallanDate).ThenBy(x => x.ChallanId).Select(x => new
            {
                x.Number, x.ChallanDate, x.CustomerNameSnapshot, x.OrderNumberSnapshot,
                x.DeliveredQuantity, x.DeliveredValueSnapshot
            }).ToListAsync(ct);
            columns.AddRange(["Challan", "Date", "Customer", "Order", "Quantity", "Value", "Age days"]);
            foreach (var x in source)
                rows.Add(new Dictionary<string, object?>
                {
                    ["Challan"] = x.Number, ["Date"] = x.ChallanDate, ["Customer"] = x.CustomerNameSnapshot,
                    ["Order"] = x.OrderNumberSnapshot, ["Quantity"] = x.DeliveredQuantity,
                    ["Value"] = x.DeliveredValueSnapshot,
                    ["Age days"] = end.DayNumber - x.ChallanDate.DayNumber
                });
            totals["Quantity"] = source.Sum(x => x.DeliveredQuantity);
            totals["Value"] = source.Sum(x => x.DeliveredValueSnapshot);
        }
        else if (code.Equals("R-X01", StringComparison.OrdinalIgnoreCase))
        {
            await access.Require("M16", "global.view_cost", ct);
            var costScopes = await access.Scopes(actorUserId, "global.view_cost", ct);
            var costAll = costScopes.Any(x => x.ScopeType == "All");
            var costBranches = costScopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var costOwn = costScopes.Any(x => x.ScopeType == "Own");
            var query = from expense in db.Set<M14Expense>().AsNoTracking()
                        join category in db.Set<M14ExpenseCategory>().AsNoTracking()
                            on new { expense.TenantId, expense.CategoryId } equals new { category.TenantId, category.CategoryId }
                        where expense.Status == "Posted" && expense.ExpenseDate >= start && expense.ExpenseDate <= end
                        select new { expense, category };
            if (!allScope) query = query.Where(x => branches.Contains(x.expense.BranchId) ||
                                                    own && x.expense.CreatedByUserId == actorUserId);
            if (!costAll) query = query.Where(x => costBranches.Contains(x.expense.BranchId) ||
                                                  costOwn && x.expense.CreatedByUserId == actorUserId);
            if (branchId.HasValue) query = query.Where(x => x.expense.BranchId == branchId);
            if (siteId.HasValue) query = query.Where(x => x.expense.SiteId == siteId);
            var source = await query.GroupBy(x => new { x.category.Name, x.category.Type })
                .Select(x => new { x.Key.Name, x.Key.Type, Amount = x.Sum(y => y.expense.Amount), Count = x.Count() })
                .OrderBy(x => x.Name).ThenBy(x => x.Type)
                .ToListAsync(ct);
            columns.AddRange(["Category", "Type", "Amount", "Count"]);
            foreach (var x in source)
                rows.Add(new Dictionary<string, object?> { ["Category"] = x.Name, ["Type"] = x.Type, ["Amount"] = x.Amount, ["Count"] = x.Count });
            totals["Amount"] = source.Sum(x => x.Amount);
            totals["Count"] = source.Sum(x => x.Count);
        }

        return new M16ReportResult(code.ToUpperInvariant(), start, end, DateTimeOffset.UtcNow, columns, rows, totals);
    }

    internal static M16ReportResult BuildReceivableAgeing(
        IEnumerable<EfReceivablesReadStore.OpenInvoice> invoices, DateOnly asOf, string? bucket)
    {
        var items = invoices.Where(invoice => invoice.InvoiceDate <= asOf)
            .Select(invoice => new { Invoice = invoice, Bucket = ReceivableAgeing.Bucket(asOf, invoice.DueDate) })
            .Where(item => bucket is null || item.Bucket == bucket)
            .OrderBy(item => item.Invoice.DueDate ?? DateOnly.MaxValue)
            .ThenBy(item => item.Invoice.InvoiceId)
            .ToArray();
        IReadOnlyDictionary<string, object?>[] rows = items.Select(item => (IReadOnlyDictionary<string, object?>)
            new Dictionary<string, object?>
            {
                ["Invoice"] = item.Invoice.Number,
                ["Customer"] = item.Invoice.CustomerNameSnapshot,
                ["Invoice date"] = item.Invoice.InvoiceDate,
                ["Due date"] = item.Invoice.DueDate,
                ["Ageing"] = item.Bucket,
                ["Invoice amount"] = item.Invoice.TotalAmount,
                ["Outstanding"] = item.Invoice.Outstanding
            }).ToArray();

        return new M16ReportResult(ReceivableAgeing.ReportCode, asOf, asOf, DateTimeOffset.UtcNow,
            ["Invoice", "Customer", "Invoice date", "Due date", "Ageing", "Invoice amount", "Outstanding"],
            rows, new Dictionary<string, object?>
            {
                ["Invoice amount"] = items.Sum(item => item.Invoice.TotalAmount),
                ["Outstanding"] = items.Sum(item => item.Invoice.Outstanding)
            }, items.Select(item => item.Invoice.InvoiceId).ToArray());
    }
}
