using Berynx.Application.Procurement;
using Berynx.Domain.Accounting;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementReadStore(BerynxDbContext db) : IProcurementReadStore
{
    public async Task<object> ListPurchaseOrdersAsync(
        Guid actorUserId, int page, int pageSize, string? status, Guid? supplierPartyId, Guid? salesOrderId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> viewScopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes, CancellationToken ct)
    {
        var query = ApplyPurchaseOrderScope(db.Set<M07PurchaseOrder>().AsNoTracking(), actorUserId, viewScopes);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);
        if (supplierPartyId is { } supplier)
            query = query.Where(x => x.SupplierPartyId == supplier);
        if (salesOrderId is { } sourceOrder)
            query = query.Where(x => x.SourceSalesOrderId == sourceOrder);

        var total = await query.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.PurchaseOrderId, x.Number, x.OrderDate, x.BranchId, x.CreatedByUserId, x.SupplierPartyId,
                x.SupplierNameSnapshot, x.SourceSalesOrderId, x.SiteId, x.Status,
                x.ExpectedDate, x.Total, x.Version
            }).ToListAsync(ct);

        var visibleRows = rows.Select(x => new
        {
            x.PurchaseOrderId, x.Number, x.OrderDate, x.SupplierPartyId, x.SupplierNameSnapshot,
            x.SourceSalesOrderId, x.SiteId, x.Status, x.ExpectedDate, x.Version,
            total = costScopes.Any(scope => scope.ScopeType switch
            {
                "All" => true,
                "Branch" => x.BranchId == scope.ScopeId,
                "Own" => x.CreatedByUserId == actorUserId,
                _ => false
            }) ? (decimal?)x.Total : null
        }).ToList();

        return new { rows = visibleRows, total, page, pageSize };
    }

    public async Task<object> ListPayablesAsync(Guid actorUserId, int page, int pageSize, string? search,
        string? due, bool msmeOnly, Guid? supplierId, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> viewScopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var rows = OpenPayables(db, actorUserId, today, viewScopes, costScopes);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLowerInvariant();
            rows = rows.Where(x => x.SupplierName.ToLower().Contains(term) ||
                x.SupplierInvoiceNumber.ToLower().Contains(term) || x.PurchaseOrderNumber.ToLower().Contains(term));
        }
        if (due == "overdue") rows = rows.Where(x => x.IsOverdue);
        if (due == "upcoming") rows = rows.Where(x => !x.IsOverdue);
        if (msmeOnly) rows = rows.Where(x => x.IsMsme);
        if (supplierId.HasValue) rows = rows.Where(x => x.SupplierPartyId == supplierId);
        if (branchId.HasValue) rows = rows.Where(x => x.BranchId == branchId);

        pageSize = Math.Clamp(pageSize, 1, 100);
        var total = await rows.CountAsync(ct);
        var pageCount = total == 0 ? 1 : (total - 1) / pageSize + 1;
        page = Math.Clamp(page, 1, pageCount);
        var items = await rows.OrderBy(x => x.DueDate).ThenBy(x => x.InvoiceDate).ThenBy(x => x.SupplierInvoiceId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var records = items.Select(x => new
        {
            x.SupplierInvoiceId, x.PurchaseOrderId, x.PurchaseOrderNumber, x.BranchId, x.SupplierPartyId,
            x.SupplierName, x.SupplierInvoiceNumber, x.InvoiceDate, x.DueDate,
            x.Total, x.RecordedPaid, x.Outstanding, x.IsOverdue, x.IsMsme,
            msmeAlert = x.IsMsme ? SupplierSettlementPolicy.MsmeAgeBand(today.DayNumber - x.InvoiceDate.DayNumber) : null
        });
        return new { rows = records, total, page, pageSize, asOf = today };
    }

    internal static IQueryable<PayableRow> OpenPayables(BerynxDbContext db, Guid actorUserId, DateOnly today,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> viewScopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes, bool useReversalDate = false)
    {
        var orders = ApplyPurchaseOrderScope(db.Set<M07PurchaseOrder>().AsNoTracking(), actorUserId, viewScopes);
        orders = ApplyPurchaseOrderScope(orders, actorUserId, costScopes);
        return from order in orders
               join invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                   on new { order.TenantId, Id = (Guid?)order.PurchaseOrderId }
                   equals new { invoice.TenantId, Id = invoice.PurchaseOrderId }
               join supplier in db.Set<M03Party>().AsNoTracking()
                   on new { order.TenantId, Id = order.SupplierPartyId }
                   equals new { supplier.TenantId, Id = supplier.PartyId }
               join voucher in db.Set<M12Voucher>().AsNoTracking()
                   on new { invoice.TenantId, Id = invoice.JournalId }
                   equals new { voucher.TenantId, Id = (Guid?)voucher.VoucherId }
               where invoice.SupplierPartyId == order.SupplierPartyId &&
                     (invoice.Status == "Posted" || invoice.Status == "Part-paid" ||
                      useReversalDate && invoice.Status == "Cancelled" && db.Set<M12Voucher>().Any(reversal =>
                          reversal.TenantId == voucher.TenantId && reversal.ReversalOfVoucherId == voucher.VoucherId &&
                          reversal.Status == "Posted" && reversal.VoucherDate > today &&
                          reversal.BranchId == voucher.BranchId && reversal.VoucherType == voucher.VoucherType &&
                          reversal.SourceModule == voucher.SourceModule && reversal.SourceEntityId == voucher.SourceEntityId)) &&
                     invoice.InvoiceDate <= today && invoice.PostedAt != null && invoice.PaidAmount < invoice.Total &&
                     voucher.Status == "Posted" && voucher.VoucherType == "Purchase" && voucher.SourceModule == "M07" &&
                     voucher.SourceEntityId == invoice.SupplierInvoiceId && voucher.BranchId == order.BranchId &&
                     voucher.ReversalOfVoucherId == null &&
                     !db.Set<M12Voucher>().Any(reversal => reversal.TenantId == voucher.TenantId &&
                         reversal.ReversalOfVoucherId == voucher.VoucherId && reversal.Status == "Posted" &&
                         (!useReversalDate || reversal.VoucherDate <= today &&
                          reversal.BranchId == voucher.BranchId && reversal.VoucherType == voucher.VoucherType &&
                          reversal.SourceModule == voucher.SourceModule && reversal.SourceEntityId == voucher.SourceEntityId))
               select new PayableRow
               {
                   SupplierInvoiceId = invoice.SupplierInvoiceId,
                   PurchaseOrderId = order.PurchaseOrderId,
                   PurchaseOrderNumber = order.Number,
                   BranchId = voucher.BranchId,
                   SupplierPartyId = order.SupplierPartyId,
                   SupplierName = order.SupplierNameSnapshot,
                   SupplierInvoiceNumber = invoice.SupplierInvoiceNumber,
                   InvoiceDate = invoice.InvoiceDate,
                   DueDate = invoice.DueDate,
                   Total = invoice.Total,
                   RecordedPaid = invoice.PaidAmount,
                   Outstanding = invoice.Total - invoice.PaidAmount,
                   IsOverdue = invoice.DueDate < today,
                   IsMsme = supplier.IsMsme
               };
    }

    private static IQueryable<M07PurchaseOrder> ApplyPurchaseOrderScope(IQueryable<M07PurchaseOrder> query,
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return query.Where(x => (own && x.CreatedByUserId == actorUserId) ||
            (x.BranchId.HasValue && branches.Contains(x.BranchId.Value)));
    }

    internal sealed class PayableRow
    {
        public Guid SupplierInvoiceId { get; init; }
        public Guid PurchaseOrderId { get; init; }
        public required string PurchaseOrderNumber { get; init; }
        public Guid BranchId { get; init; }
        public Guid SupplierPartyId { get; init; }
        public required string SupplierName { get; init; }
        public required string SupplierInvoiceNumber { get; init; }
        public DateOnly InvoiceDate { get; init; }
        public DateOnly DueDate { get; init; }
        public decimal Total { get; init; }
        public decimal RecordedPaid { get; init; }
        public decimal Outstanding { get; init; }
        public bool IsOverdue { get; init; }
        public bool IsMsme { get; init; }
    }

    public async Task<ProcurementScopeContext?> GetPurchaseOrderScopeAsync(Guid purchaseOrderId, CancellationToken ct) =>
        await db.Set<M07PurchaseOrder>().AsNoTracking()
            .Where(x => x.PurchaseOrderId == purchaseOrderId)
            .Select(x => new ProcurementScopeContext(x.BranchId, x.CreatedByUserId))
            .SingleOrDefaultAsync(ct);

    public async Task<object?> GetPurchaseOrderDetailAsync(Guid purchaseOrderId, bool canViewCost,
        bool canPostSupplierInvoice, bool canReverseSupplierInvoice, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null) return null;

        var offerSnapshot = canViewCost ? await db.Set<M07Activity>().AsNoTracking()
            .Where(x => x.EntityType == "PurchaseOrder" && x.EntityId == purchaseOrderId && x.Action == "Supplier offers selected")
            .Select(x => x.DetailJson).SingleOrDefaultAsync(ct) : null;
        var lines = await db.Set<M07PurchaseOrderLine>().AsNoTracking()
            .Where(x => x.PurchaseOrderId == purchaseOrderId).ToListAsync(ct);
        var charges = await db.Set<M07PurchaseOrderCharge>().AsNoTracking()
            .Where(x => x.PurchaseOrderId == purchaseOrderId).ToListAsync(ct);
        var receipts = await db.Set<M07GoodsReceipt>().AsNoTracking()
            .Where(x => x.PurchaseOrderId == purchaseOrderId)
            .OrderByDescending(x => x.ReceiptDate).ToListAsync(ct);
        var invoices = await db.Set<M07SupplierInvoice>().AsNoTracking()
            .Where(x => x.PurchaseOrderId == purchaseOrderId)
            .OrderByDescending(x => x.InvoiceDate)
            .Select(x => new { x.SupplierInvoiceId, x.Number, x.SupplierInvoiceNumber, x.Status, x.Total, x.PaidAmount,
                x.Version, CanReverse = canReverseSupplierInvoice && x.SubmissionFingerprint != null &&
                x.JournalId != null && x.Status == "Posted" && x.PaidAmount == 0 && x.TdsWithheld == 0 })
            .ToListAsync(ct);

        var visibleInvoices = canViewCost ? (object)invoices : invoices.Select(x => new
        {
            x.SupplierInvoiceId, x.Number, x.SupplierInvoiceNumber, x.Status,
            Total = (decimal?)null, PaidAmount = (decimal?)null
        }).ToList();
        var visibleLines = canViewCost ? (object)lines : lines.Select(x => new
        {
            x.PurchaseOrderLineId, x.PurchaseOrderId, x.SourceSalesOrderLineId,
            x.ProductId, x.ProductCodeSnapshot, x.ProductNameSnapshot, x.ProductCategorySnapshot,
            x.UnitCode, x.Traceable, x.OrderedQuantity, x.ReceivedQuantity,
            Rate = (decimal?)null, GstPercent = (decimal?)null,
            TaxableAmount = (decimal?)null, TaxAmount = (decimal?)null, Total = (decimal?)null
        }).ToList();

        return new
        {
            order.PurchaseOrderId, order.Number, order.OrderDate, order.BranchId,
            order.SupplierPartyId, order.SupplierNameSnapshot, order.SupplierGstinSnapshot,
            order.SourceSalesOrderId, order.SiteId, order.Status, order.ExpectedDate,
            order.PaymentTermsSnapshot, order.DeliveryTermsSnapshot, order.Notes,
            subtotal = canViewCost ? order.Subtotal : (decimal?)null,
            chargesTotal = canViewCost ? order.ChargesTotal : (decimal?)null,
            taxTotal = canViewCost ? order.TaxTotal : (decimal?)null,
            total = canViewCost ? order.Total : (decimal?)null,
            order.ApprovalRequestId, order.Version, lines = visibleLines,
            charges = canViewCost ? charges : null,
            supplierOfferSnapshot = offerSnapshot is null ? (System.Text.Json.JsonElement?)null
                : System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(offerSnapshot),
            receipts, invoices = visibleInvoices, canPostSupplierInvoice
        };
    }

    public async Task<object> GetPurchaseRateHistoryAsync(Guid supplierPartyId, Guid productId, CancellationToken ct)
    {
        var rows = await (from line in db.Set<M07SupplierInvoiceLine>().AsNoTracking()
                          join invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                              on new { line.TenantId, line.SupplierInvoiceId } equals
                                 new { invoice.TenantId, invoice.SupplierInvoiceId }
                          where invoice.SupplierPartyId == supplierPartyId &&
                                line.ProductId == productId && invoice.JournalId != null &&
                                (invoice.Status == "Posted" || invoice.Status == "Part-paid" || invoice.Status == "Paid")
                          orderby invoice.InvoiceDate descending, line.InvoiceLineId
                          select new
                          {
                              invoice.InvoiceDate, invoice.SupplierInvoiceNumber,
                              line.Quantity, line.UnitCode, line.Rate
                          }).Take(5).ToListAsync(ct);
        return new { rows, state = rows.Count == 0 ? "No posted purchase rates" : "Actual posted supplier invoices" };
    }

    public async Task<object> GetReceiptTolerancesAsync(CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenant);
        return new
        {
            version = tenant.Version,
            steelPercent = setup.M07SteelOverReceiptTolerancePercent,
            cementPercent = setup.M07CementOverReceiptTolerancePercent
        };
    }

    public async Task<object> ListGoodsReceiptsAsync(
        Guid actorUserId, int page, int pageSize, string? status, Guid? supplierPartyId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M07GoodsReceipt>().AsNoTracking();
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x => (own && x.ReceivedByUserId == actorUserId) ||
                                     branches.Contains(x.BranchId));
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        if (supplierPartyId is { } supplier) query = query.Where(x => x.SupplierPartyId == supplier);

        var total = await query.CountAsync(ct);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var rows = await query.OrderByDescending(x => x.ReceiptDate).ThenByDescending(x => x.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.GoodsReceiptId, x.Number, x.ReceiptDate, x.PurchaseOrderId,
                x.SupplierPartyId, x.Status, x.VehicleNumber, x.NetWeight, x.Version
            }).ToListAsync(ct);
        return new { rows, total, page, pageSize };
    }

    public async Task<ProcurementScopeContext?> GetGoodsReceiptScopeAsync(Guid goodsReceiptId, CancellationToken ct) =>
        await db.Set<M07GoodsReceipt>().AsNoTracking()
            .Where(x => x.GoodsReceiptId == goodsReceiptId)
            .Select(x => new ProcurementScopeContext(x.BranchId, x.ReceivedByUserId))
            .SingleOrDefaultAsync(ct);

    public async Task<object?> GetGoodsReceiptDetailAsync(Guid goodsReceiptId, CancellationToken ct)
    {
        var receipt = await db.Set<M07GoodsReceipt>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.GoodsReceiptId == goodsReceiptId, ct);
        if (receipt is null) return null;
        var lines = await db.Set<M07GoodsReceiptLine>().AsNoTracking()
            .Where(x => x.GoodsReceiptId == goodsReceiptId).ToListAsync(ct);
        return new { receipt, lines };
    }
}
