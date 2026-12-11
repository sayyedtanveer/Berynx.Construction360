using Berynx.Application.Reports;
using Berynx.Domain.Accounting;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Reports;

internal static class GoodsReceivedNotBilledQuery
{
    internal sealed record ReceiptLine(Guid ReceiptId, string ReceiptNumber, DateOnly ReceiptDate, string Supplier,
        string Product, string Unit, decimal Received, decimal Damaged, decimal Short, decimal Billed, decimal Rate);

    internal static IQueryable<ReceiptLine> Build(BerynxDbContext db, DateOnly asOf, Guid? branchId, Guid? productId,
        GoodsReceivedNotBilledFilter? filter, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var receipts = db.Set<M07GoodsReceipt>().AsNoTracking()
            .Where(x => x.Status == "Posted" && x.ReceiptDate <= asOf);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue)
                .Select(x => x.ScopeId!.Value).ToArray();
            receipts = receipts.Where(x => branches.Contains(x.BranchId));
        }
        if (branchId.HasValue) receipts = receipts.Where(x => x.BranchId == branchId);
        if (filter?.MinimumAgeDays is int minAge && minAge > 0)
        {
            var latestReceiptDate = DateOnly.FromDayNumber(Math.Max(0, asOf.DayNumber - minAge));
            receipts = minAge > asOf.DayNumber ? receipts.Where(_ => false)
                : receipts.Where(x => x.ReceiptDate <= latestReceiptDate);
        }

        var orderLines = db.Set<M07PurchaseOrderLine>().AsNoTracking();
        if (productId.HasValue) orderLines = orderLines.Where(x => x.ProductId == productId);
        if (!string.IsNullOrWhiteSpace(filter?.Product))
        {
            var query = filter.Product.Trim().ToLowerInvariant();
            orderLines = orderLines.Where(x => x.ProductNameSnapshot.ToLower().Contains(query) ||
                x.ProductCodeSnapshot.ToLower().Contains(query));
        }
        var orders = db.Set<M07PurchaseOrder>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(filter?.Supplier))
        {
            var query = filter.Supplier.Trim().ToLowerInvariant();
            orders = orders.Where(x => x.SupplierNameSnapshot.ToLower().Contains(query));
        }

        var vouchers = db.Set<M12Voucher>().AsNoTracking().Where(x => x.Status == "Posted" &&
            x.SourceModule == "M07" && x.VoucherType == "Purchase" && x.VoucherDate <= asOf);
        var billed = from invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                     join line in db.Set<M07SupplierInvoiceLine>().AsNoTracking()
                         on new { invoice.TenantId, invoice.SupplierInvoiceId } equals new { line.TenantId, line.SupplierInvoiceId }
                     join voucher in vouchers on new { invoice.TenantId, invoice.JournalId }
                         equals new { voucher.TenantId, JournalId = (Guid?)voucher.VoucherId }
                     where invoice.PostedAt != null && invoice.SubmissionFingerprint != null && voucher.ReversalOfVoucherId == null &&
                         voucher.SourceEntityId == invoice.SupplierInvoiceId && voucher.VoucherDate == invoice.InvoiceDate &&
                         invoice.Total == voucher.TotalDebit && invoice.Total == voucher.TotalCredit &&
                         !vouchers.Any(reversal => reversal.TenantId == voucher.TenantId && reversal.BranchId == voucher.BranchId &&
                             reversal.ReversalOfVoucherId == voucher.VoucherId && reversal.SourceEntityId == invoice.SupplierInvoiceId &&
                             reversal.TotalDebit == voucher.TotalDebit && reversal.TotalCredit == voucher.TotalCredit)
                     select new { line, invoice, voucher.BranchId };

        return from receipt in receipts
               join line in db.Set<M07GoodsReceiptLine>().AsNoTracking() on new { receipt.TenantId, receipt.GoodsReceiptId }
                   equals new { line.TenantId, line.GoodsReceiptId }
               join order in orders on new { receipt.TenantId, receipt.PurchaseOrderId, receipt.SupplierPartyId, BranchId = (Guid?)receipt.BranchId }
                   equals new { order.TenantId, order.PurchaseOrderId, order.SupplierPartyId, order.BranchId }
               join purchase in orderLines on new { line.TenantId, line.PurchaseOrderLineId, order.PurchaseOrderId }
                   equals new { purchase.TenantId, purchase.PurchaseOrderLineId, purchase.PurchaseOrderId }
               let billedQuantity = billed.Where(x => x.line.TenantId == line.TenantId && x.BranchId == receipt.BranchId &&
                   x.invoice.PurchaseOrderId == order.PurchaseOrderId && x.invoice.SupplierPartyId == order.SupplierPartyId &&
                   x.line.GoodsReceiptLineId == line.GoodsReceiptLineId && x.line.PurchaseOrderLineId == purchase.PurchaseOrderLineId)
                   .Sum(x => (decimal?)x.line.Quantity) ?? 0m
               where line.ReceivedQuantity - line.DamagedQuantity - line.ShortQuantity > billedQuantity
               orderby receipt.ReceiptDate, receipt.Number, receipt.GoodsReceiptId, line.GoodsReceiptLineId
               select new ReceiptLine(receipt.GoodsReceiptId, receipt.Number, receipt.ReceiptDate,
                   order.SupplierNameSnapshot, purchase.ProductNameSnapshot, purchase.UnitCode,
                   line.ReceivedQuantity, line.DamagedQuantity, line.ShortQuantity, billedQuantity, purchase.Rate);
    }

    internal static M16ReportResult Report(IReadOnlyList<ReceiptLine> lines, DateOnly asOf)
    {
        var rows = new List<IReadOnlyDictionary<string, object?>>(lines.Count);
        var sourceIds = new List<Guid>(lines.Count);
        var total = 0m;
        foreach (var line in lines)
        {
            var quantity = SupplierSettlementPolicy.RemainingAcceptedQuantity(line.Received, line.Damaged, line.Short, line.Billed);
            if (quantity == 0m) continue;
            var value = decimal.Round(quantity * line.Rate, 2, MidpointRounding.AwayFromZero);
            total += value;
            rows.Add(new Dictionary<string, object?>
            {
                ["Goods receipt"] = line.ReceiptNumber, ["Receipt date"] = line.ReceiptDate, ["Supplier"] = line.Supplier,
                ["Product"] = line.Product, ["UOM"] = line.Unit, ["Unbilled quantity"] = quantity,
                ["Value at PO rate (excl. GST)"] = value, ["Age days"] = asOf.DayNumber - line.ReceiptDate.DayNumber
            });
            sourceIds.Add(line.ReceiptId);
        }
        return new M16ReportResult(GoodsReceivedNotBilledFilter.ReportCode, asOf, asOf, DateTimeOffset.UtcNow,
            ["Goods receipt", "Receipt date", "Supplier", "Product", "UOM", "Unbilled quantity", "Value at PO rate (excl. GST)", "Age days"],
            rows, new Dictionary<string, object?> { ["Value at PO rate (excl. GST)"] = total }, sourceIds);
    }
}
