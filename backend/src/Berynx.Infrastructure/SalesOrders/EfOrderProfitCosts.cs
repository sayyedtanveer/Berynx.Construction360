using System.Text.Json;
using System.Globalization;
using Berynx.Application.SalesOrders;
using Berynx.Domain.Accounting;
using Berynx.Domain.Delivery;
using Berynx.Domain.Expenses;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Procurement;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Procurement;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.SalesOrders;

public sealed partial class EfOrderOverviewReadStore
{
    private async Task<OrderCostOverview?> ReadProfitCosts(Guid tenant, Guid orderId, string? frozen, Guid user,
        ReadScope invoiceScope, CancellationToken ct)
    {
        var purchaseScope = await ReadScopeAsync("M07", "m07.purchase_orders.view", user, ct);
        var costScope = await ReadScopeAsync("M07", "global.view_cost", user, ct);
        var accountScope = await ReadScopeAsync("M12", "m12.vouchers.view", user, ct);
        var snapshot = frozen is null ? null : JsonSerializer.Deserialize<ConfirmedPurchaseCosts>(frozen, PurchaseCostEvidence.Json);
        if (!purchaseScope.All || !costScope.All || !accountScope.All) return null;

        var sources = from purchase in db.Set<M07PurchaseOrder>()
                      join line in db.Set<M07PurchaseOrderLine>() on new { purchase.TenantId, purchase.PurchaseOrderId }
                          equals new { line.TenantId, line.PurchaseOrderId }
                      join orderLine in db.Set<M06SalesOrderLine>() on
                          new { line.TenantId, LineId = line.SourceSalesOrderLineId, line.ProductId, line.UnitCode }
                          equals new { orderLine.TenantId, LineId = (Guid?)orderLine.LineId, orderLine.ProductId, orderLine.UnitCode }
                      where purchase.SourceSalesOrderId == orderId && orderLine.SalesOrderId == orderId &&
                          (purchase.Status == "Approved" || purchase.Status == "Sent" ||
                           purchase.Status == "Partially received" || purchase.Status == "Received" || purchase.Status == "Closed")
                      select new { Purchase = purchase, Line = line, OrderLineId = orderLine.LineId };
        var bills = from source in sources
                    join line in db.Set<M07SupplierInvoiceLine>() on
                        new { source.Line.TenantId, PurchaseOrderLineId = (Guid?)source.Line.PurchaseOrderLineId }
                        equals new { line.TenantId, line.PurchaseOrderLineId }
                    join invoice in db.Set<M07SupplierInvoice>() on new { line.TenantId, line.SupplierInvoiceId }
                        equals new { invoice.TenantId, invoice.SupplierInvoiceId }
                    join voucher in db.Set<M12Voucher>() on new { invoice.TenantId, VoucherId = invoice.JournalId }
                        equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
                    where invoice.PurchaseOrderId == source.Purchase.PurchaseOrderId &&
                        invoice.PostedAt != null && invoice.SubmissionFingerprint != null &&
                        line.GoodsReceiptLineId != null && line.UnitCode == source.Line.UnitCode &&
                        line.ProductId == source.Line.ProductId &&
                        (invoice.Status == "Posted" || invoice.Status == "Part-paid" || invoice.Status == "Paid") &&
                        voucher.SourceModule == "M07" && voucher.SourceEntityId == invoice.SupplierInvoiceId &&
                        voucher.Status == "Posted" && voucher.ReversalOfVoucherId == null
                    select new
                    {
                        Id = line.InvoiceLineId, Kind = "supplierInvoice",
                        ParentId = source.Purchase.PurchaseOrderId, invoice.Number, At = invoice.PostedAt!.Value,
                        OwnerId = invoice.RecordedByUserId, source.OrderLineId, line.Quantity,
                        Unit = line.UnitCode, Amount = line.TaxableAmount,
                        CommittedRate = source.Line.OrderedQuantity > 0
                            ? (decimal?)(source.Line.TaxableAmount / source.Line.OrderedQuantity) : null
                    };
        var commitments = sources.Select(x => new
        {
            Id = x.Line.PurchaseOrderLineId, Kind = "purchaseOrder",
            ParentId = x.Purchase.PurchaseOrderId, x.Purchase.Number, At = x.Purchase.UpdatedAt,
            OwnerId = (Guid?)x.Purchase.CreatedByUserId, x.OrderLineId, Quantity = x.Line.OrderedQuantity,
            Unit = x.Line.UnitCode, Amount = x.Line.TaxableAmount, CommittedRate = (decimal?)null
        });
        var committed = await sources.SumAsync(x => (decimal?)x.Line.TaxableAmount, ct);
        // Select each PO once because multiple order lines can share the same charge total.
        var committedCharges = await db.Set<M07PurchaseOrder>().AsNoTracking()
            .Where(order => sources.Any(source => source.Purchase.PurchaseOrderId == order.PurchaseOrderId))
            .SumAsync(order => (decimal?)order.ChargesTotal, ct);
        var material = await bills.Select(x => (decimal?)x.Amount).SumAsync(ct);
        var sourceRows = await commitments.Concat(bills).OrderByDescending(x => x.At).ThenBy(x => x.Id)
            .Take(Limit + 1).ToListAsync(ct);
        var baseline = snapshot?.Lines.ToDictionary(x => x.OrderLineId);
        var configuredThreshold = configuration[$"Phase1:ProfitLeakage:OrderPriceVariancePercent:{tenant:D}"];
        decimal? threshold = decimal.TryParse(configuredThreshold, NumberStyles.Number,
            CultureInfo.InvariantCulture, out var value) && value is >= 0 and <= 100 ? value : null;
        var projected = sourceRows.Take(Limit).Select(x =>
        {
            var expected = x.Kind == "supplierInvoice" && baseline?.GetValueOrDefault(x.OrderLineId)?.Source is { } rate
                ? PurchaseCostEvidence.ValueFor(rate.Rate, x.Quantity) : null;
            var difference = x.Amount - expected;
            var alert = threshold.HasValue && expected > 0 && difference > expected * threshold.Value / 100m;
            return new OrderCostSource(x.Id, x.Kind, x.ParentId, x.Number, x.At, x.OwnerId, x.OrderLineId,
                x.Quantity, x.Unit, x.Amount, difference, alert, x.CommittedRate is { } committedRate
                    ? x.Amount - decimal.Round(committedRate * x.Quantity, 2, MidpointRounding.AwayFromZero) : null);
        }).ToArray();

        decimal? revenue = null;
        if (invoiceScope.All)
        {
            var postedRevenue = from line in db.Set<M10InvoiceLine>()
                join invoice in db.Set<M10Invoice>() on new { line.TenantId, line.InvoiceId }
                    equals new { invoice.TenantId, invoice.InvoiceId }
                where line.SalesOrderId == orderId && invoice.Status == "Posted" && invoice.VoucherId != null
                select line.TaxableAmount;
            var posted = await postedRevenue.GroupBy(_ => 1).Select(x => x.Sum()).ToListAsync(ct);
            revenue = posted.Count == 0 ? null : posted[0];
        }
        var expenses = await ReadTripExpense(orderId, user, ct);
        return new(snapshot?.SalesNetOfGst, snapshot?.EstimatedMaterialCost,
            committed == 0 && !await sources.AnyAsync(ct) ? null : committed,
            material == 0 && !await bills.AnyAsync(ct) ? null : material,
            revenue, projected, sourceRows.Count > Limit, "Awaiting complete attributable direct costs",
            expenses.Amount, expenses.Excluded, threshold, committed.HasValue ? committedCharges : null);
    }

    private async Task<(decimal? Amount, int? Excluded)> ReadTripExpense(Guid orderId, Guid user, CancellationToken ct)
    {
        var expenseScope = await ReadScopeAsync("M14", "m14.expenses.view", user, ct);
        var tripsScope = await ReadScopeAsync("M08", "m08.dispatch.view", user, ct);
        if (!expenseScope.All || !tripsScope.All) return (null, null);
        var sources = from expense in db.Set<M14Expense>()
                      join voucher in db.Set<M12Voucher>() on new { expense.TenantId, expense.VoucherId }
                          equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
                      join trip in db.Set<M08Trip>() on new { expense.TenantId, expense.TripId }
                          equals new { trip.TenantId, TripId = (Guid?)trip.TripId }
                      join pour in db.Set<M08Pour>() on new { trip.TenantId, trip.PourId }
                          equals new { pour.TenantId, pour.PourId }
                      where pour.SalesOrderId == orderId &&
                          (expense.SalesOrderId == null || expense.SalesOrderId == orderId) &&
                          expense.BranchId == trip.BranchId && expense.Status == "Posted" && expense.PostedAt != null &&
                          voucher.SourceModule == "M14" && voucher.SourceEntityId == expense.ExpenseId &&
                          voucher.Status == "Posted" && voucher.ReversalOfVoucherId == null
                      select new
                      {
                          Amount = expense.Amount - expense.GstAmount,
                          Ambiguous = expense.VendorPartyId == null || expense.SupplierBillNumber == "" ||
                              db.Set<M07SupplierInvoice>().Any(bill => bill.TenantId == expense.TenantId &&
                                  bill.SupplierPartyId == expense.VendorPartyId &&
                                  bill.SupplierInvoiceNumber.ToUpper() == expense.SupplierBillNumber.Trim().ToUpper() &&
                                  (bill.Status == "Posted" || bill.Status == "Part-paid" || bill.Status == "Paid"))
                      };
        var amounts = await sources.GroupBy(x => x.Ambiguous)
            .Select(x => new { Ambiguous = x.Key, Count = x.Count(), Amount = x.Sum(y => y.Amount) }).ToListAsync(ct);
        return (amounts.SingleOrDefault(x => !x.Ambiguous)?.Amount,
            amounts.SingleOrDefault(x => x.Ambiguous)?.Count ?? 0);
    }
}
