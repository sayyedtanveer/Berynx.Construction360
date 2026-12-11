using System.Data;
using Berynx.Application.SalesOrders;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Crm;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Procurement;
using Berynx.Domain.Quality;
using Berynx.Domain.Quotations;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Invoicing;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Berynx.Infrastructure.SalesOrders;

public sealed partial class EfOrderOverviewReadStore(
    BerynxDbContext db, ITenantModuleAccess access, IConfiguration configuration) : IOrderOverviewReadStore
{
    private const int Limit = 50;

    public async Task<OrderOverview?> ReadAsync(Guid orderId, Guid userId, bool includeDelivery, CancellationToken ct)
    {
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var order = await db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId)
            .Select(x => new
            {
                x.TenantId, x.BranchId, x.SalesOwnerUserId, x.SourceQuotationId,
                x.ApprovalRequestId, x.EstimatedMarginPercent, x.ConfirmedPurchaseCostsJson
            }).SingleOrDefaultAsync(ct);
        if (order is null) return null;

        // Every source is restricted independently of M06 order access.
        var tenant = order.TenantId;
        var quotations = db.Set<M05Quotation>().Where(x => x.TenantId == tenant && x.QuotationId == order.SourceQuotationId);
        var purchases = db.Set<M07PurchaseOrder>().Where(x => x.TenantId == tenant && x.SourceSalesOrderId == orderId);
        var pours = db.Set<M08Pour>().Where(x => x.TenantId == tenant && x.SalesOrderId == orderId);
        var trips = from trip in db.Set<M08Trip>()
                    join pour in pours on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
                    select trip;
        var challans = db.Set<M09DeliveryChallan>().Where(x => x.TenantId == tenant && x.SalesOrderId == orderId);
        var invoiceLines = db.Set<M10InvoiceLine>().Where(x => x.TenantId == tenant && x.SalesOrderId == orderId);
        var invoices = db.Set<M10Invoice>().Where(x => x.TenantId == tenant &&
            invoiceLines.Any(l => l.InvoiceId == x.InvoiceId));
        var disputes = db.Set<M19Dispute>().Where(x => x.TenantId == tenant &&
            (x.SalesOrderId == orderId ||
             trips.Any(t => t.TripId == x.TripId) ||
             challans.Any(c => c.ChallanId == x.ChallanId) ||
             db.Set<M19DisputeInvoice>().Any(link => link.TenantId == tenant && link.DisputeId == x.DisputeId &&
                invoices.Any(i => i.InvoiceId == link.InvoiceId))));

        var enquiry = await ReadSectionAsync("enquiries", "M04", "m04.enquiries.view", userId,
            db.Set<M04Enquiry>().Where(x => x.TenantId == tenant &&
                (x.LinkedSalesOrderId == orderId || quotations.Any(q => q.SourceEnquiryId == x.EnquiryId)))
                .Select(x => new Source { Id = x.EnquiryId, Label = x.Number, Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Owner = x.OwnerUserId, Plant = null, Parent = null }), ct);
        var quotation = await ReadSectionAsync("quotations", "M05", "m05.quotations.view", userId,
            quotations.Select(x => new Source { Id = x.QuotationId, Label = x.Number ?? "Draft quotation",
                Status = x.Status, At = x.CreatedAt, Branch = x.BranchId, Owner = x.SalespersonUserId, Plant = null, Parent = null }), ct);
        var approvals = await ReadSectionAsync("approvals", "M02", "approvals.view", userId,
            db.Set<M02ApprovalRequest>().Where(x => x.TenantId == tenant && x.RequesterUserId == userId &&
                (x.RequestId == order.ApprovalRequestId ||
                 quotations.Any(q => q.ApprovalRequestId == x.RequestId) ||
                 db.Set<M06DeliverySchedule>().Any(s => s.TenantId == tenant && s.SalesOrderId == orderId &&
                    s.ApprovalRequestId == x.RequestId) ||
                 db.Set<M06Amendment>().Any(a => a.TenantId == tenant && a.SalesOrderId == orderId &&
                    a.ApprovalRequestId == x.RequestId)))
                .Select(x => new Source { Id = x.RequestId, Label = "Approval request", Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Plant = x.PlantId, Owner = x.RequesterUserId, Parent = null }), ct);
        var purchaseOrders = await ReadSectionAsync("purchaseOrders", "M07", "m07.purchase_orders.view", userId,
            purchases.Select(x => new Source { Id = x.PurchaseOrderId, Label = x.Number, Status = x.Status,
                At = x.CreatedAt, Branch = x.BranchId, Owner = x.CreatedByUserId, Plant = null, Parent = null }), ct);
        var goodsReceipts = await ReadSectionAsync("goodsReceipts", "M07", "m07.goods_receipts.view", userId,
            db.Set<M07GoodsReceipt>().Where(x => x.TenantId == tenant && purchases.Any(p => p.PurchaseOrderId == x.PurchaseOrderId))
                .Select(x => new Source { Id = x.GoodsReceiptId, Label = x.Number, Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Owner = x.ReceivedByUserId, Plant = null, Parent = null }), ct);
        var schedules = await ReadSectionAsync("schedules", "M06", "m06.orders.view", userId,
            db.Set<M06DeliverySchedule>().Where(x => x.TenantId == tenant && x.SalesOrderId == orderId)
                .Select(x => new Source { Id = x.ScheduleId, Label = "Delivery schedule", Status = x.Status,
                    At = x.CreatedAt, Branch = order.BranchId, Plant = x.PreferredPlantId,
                    Owner = order.SalesOwnerUserId, Parent = null }), ct);
        var delivery = await ReadSectionAsync("trips", "M08", "m08.dispatch.view", userId,
            from trip in trips
            join pour in pours on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
            select new Source { Id = trip.TripId, Label = trip.Number, Status = trip.Status, At = trip.CreatedAt,
                Branch = pour.BranchId, Plant = pour.PlantId, Owner = pour.CreatedByUserId, Parent = pour.PourId }, ct);
        var challanScope = await ReadScopeAsync("M09", "m09.challans.view", userId, ct);
        var challan = await ReadSectionAsync("challans", challanScope,
            challans.Select(x => new Source { Id = x.ChallanId, Label = x.Number, Status = x.Status,
                At = x.DeliveredAt, Branch = x.BranchId, Plant = null, Owner = null, Parent = null }), ct);
        var invoiceScope = await ReadScopeAsync("M10", "m10.invoices.view", userId, ct);
        var invoice = await ReadSectionAsync("invoices", invoiceScope,
            invoices.Select(x => new Source { Id = x.InvoiceId, Label = x.Number, Status = x.Status,
                At = x.CreatedAt, Branch = x.BranchId, Plant = null, Owner = null, Parent = null }), ct);
        var note = await ReadSectionAsync("notes", "M11", "m11.receipts.view", userId,
            db.Set<M11Note>().Where(x => x.TenantId == tenant && invoices.Any(i => i.InvoiceId == x.InvoiceId))
                .Select(x => new Source { Id = x.NoteId, Label = x.Number, Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Plant = null, Owner = null, Parent = null }), ct);
        var receipt = await ReadSectionAsync("receipts", "M11", "m11.receipts.view", userId,
            db.Set<M11Receipt>().Where(x => x.TenantId == tenant &&
                (invoices.Any(i => i.InvoiceId == x.WriteOffInvoiceId) ||
                 db.Set<M11ReceiptAllocation>().Any(a => a.TenantId == tenant && a.ReceiptId == x.ReceiptId &&
                    invoices.Any(i => i.InvoiceId == a.InvoiceId))))
                .Select(x => new Source { Id = x.ReceiptId, Label = x.Number, Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Plant = null, Owner = null, Parent = null }), ct);
        var vouchers = await ReadSectionAsync("vouchers", "M12", "m12.vouchers.view", userId,
            db.Set<M12Voucher>().Where(x => x.TenantId == tenant && db.Set<M12VoucherLine>()
                .Any(l => l.TenantId == tenant && l.VoucherId == x.VoucherId && l.SalesOrderId == orderId))
                .Select(x => new Source { Id = x.VoucherId, Label = x.Number, Status = x.Status,
                    At = x.CreatedAt, Branch = x.BranchId, Plant = null, Owner = null, Parent = null }), ct);
        var dispute = await ReadSectionAsync("disputes", "M19", "m19.disputes.view", userId,
            disputes.Select(x => new Source { Id = x.DisputeId, Label = x.Type, Status = x.Status,
                At = x.OpenedAt, Branch = x.BranchId, Owner = x.OwnerUserId, Plant = null, Parent = null }), ct);

        var quantities = await ReadQuantitiesAsync(tenant, orderId, userId, challanScope, invoiceScope, ct);
        var reconciliation = includeDelivery
            ? await ReadDeliveryAsync(tenant, orderId, userId, quantities, ct)
            : null;
        var canViewCost = await access.CanAccess("M06", userId, "global.view_cost", order.BranchId,
            null, order.SalesOwnerUserId, ct, write: false);
        var costs = canViewCost
            ? await ReadProfitCosts(tenant, orderId, order.ConfirmedPurchaseCostsJson, userId, invoiceScope, ct)
            : null;
        return new OrderOverview(
            [enquiry, quotation, approvals, purchaseOrders, goodsReceipts, schedules, delivery,
             challan, invoice, note, receipt, vouchers, dispute], quantities,
            canViewCost ? order.EstimatedMarginPercent : null, reconciliation, costs);
    }

    private async Task<OrderOverviewQuantity[]> ReadQuantitiesAsync(Guid tenant, Guid orderId, Guid userId,
        ReadScope challanScope, ReadScope invoiceScope, CancellationToken ct)
    {
        // Partial branch/plant/own views cannot establish a whole-order total.
        var billingScope = await ReadScopeAsync("M10", "m10.invoices.create", userId, ct);
        var lines = await db.Set<M06SalesOrderLine>().AsNoTracking()
            .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId)
            .OrderBy(x => x.ProductNameSnapshot).ThenBy(x => x.LineId)
            .Select(x => new { x.LineId, x.ProductNameSnapshot, x.UnitCode, x.OrderedQuantity })
            .ToListAsync(ct);
        var accepted = challanScope.All
            ? await BillableChallansQuery.Verified(db)
                .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId && x.Status == "Delivered")
                .GroupBy(x => new { LineId = x.SalesOrderLineId, Unit = x.UnitCodeSnapshot })
                .Select(g => new { g.Key, Quantity = g.Sum(x => x.DeliveredQuantity) })
                .ToDictionaryAsync(x => (x.Key.LineId, x.Key.Unit), x => x.Quantity, ct)
            : null;
        var eligible = billingScope.All && challanScope.All
            ? await BillableChallansQuery.Eligible(db)
                .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId)
                .GroupBy(x => new { LineId = x.SalesOrderLineId, Unit = x.UnitCodeSnapshot })
                .Select(g => new { g.Key, Quantity = g.Sum(x => x.DeliveredQuantity) })
                .ToDictionaryAsync(x => (x.Key.LineId, x.Key.Unit), x => x.Quantity, ct)
            : null;
        var posted = invoiceScope.All
            ? await (from line in db.Set<M10InvoiceLine>()
                     join invoice in db.Set<M10Invoice>()
                         on new { line.TenantId, line.InvoiceId } equals new { invoice.TenantId, invoice.InvoiceId }
                     where line.TenantId == tenant && line.SalesOrderId == orderId && invoice.Status == "Posted"
                     group line by new { LineId = line.SalesOrderLineId, Unit = line.UnitCodeSnapshot } into quantities
                     select new { quantities.Key, Quantity = quantities.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => (x.Key.LineId, x.Key.Unit), x => x.Quantity, ct)
            : null;
        return lines.Select(x => new OrderOverviewQuantity(x.LineId, x.ProductNameSnapshot, x.UnitCode,
            x.OrderedQuantity, GetQuantity(accepted, x.LineId, x.UnitCode),
            GetQuantity(eligible, x.LineId, x.UnitCode), GetQuantity(posted, x.LineId, x.UnitCode))).ToArray();
    }

    internal static decimal? GetQuantity(
        IReadOnlyDictionary<(Guid Line, string Unit), decimal>? totals, Guid line, string unit)
    {
        if (totals is null || totals.Keys.Any(key => key.Line == line && key.Unit != unit)) return null;
        return totals.GetValueOrDefault((line, unit));
    }

    private async Task<ReadScope> ReadScopeAsync(string module, string permission, Guid userId, CancellationToken ct)
    {
        try { await access.RequireModule(module, write: false, cancellationToken: ct); }
        catch (UnauthorizedAccessException) { return new(false, [], [], false, userId); }

        var grants = await access.Scopes(userId, permission, ct);
        Guid[] Ids(string scope) => grants.Where(x => x.ScopeType == scope && x.ScopeId.HasValue)
            .Select(x => x.ScopeId!.Value).ToArray();
        return new(grants.Any(x => x.ScopeType == "All"), Ids("Branch"), Ids("Plant"),
            grants.Any(x => x.ScopeType == "Own"), userId);
    }

    private async Task<OrderOverviewSection> ReadSectionAsync(string kind, string module, string permission,
        Guid userId, IQueryable<Source> source, CancellationToken ct) =>
        await ReadSectionAsync(kind, await ReadScopeAsync(module, permission, userId, ct), source, ct);

    private static async Task<OrderOverviewSection> ReadSectionAsync(string kind, ReadScope scope,
        IQueryable<Source> source, CancellationToken ct)
    {
        if (!scope.All && !scope.Own && scope.Branches.Length == 0 && scope.Plants.Length == 0)
            return new(kind, "restricted", []);

        // The returned shape carries no scope dimensions, contacts, amounts, notes, or raw snapshots.
        if (!scope.All)
            source = source.Where(x => (x.Branch.HasValue && scope.Branches.Contains(x.Branch.Value)) ||
                (x.Plant.HasValue && scope.Plants.Contains(x.Plant.Value)) ||
                (scope.Own && x.Owner == scope.UserId));
        var rows = await source.OrderByDescending(x => x.At).ThenBy(x => x.Id).Take(Limit + 1)
            .Select(x => new OrderOverviewRecord(x.Id, x.Label == "" ? "Draft" : x.Label, x.Status, x.At, x.Parent))
            .ToArrayAsync(ct);
        if (rows.Length > Limit) return new(kind, "available", rows[..Limit], HasMore: true);
        return new(kind, rows.Length > 0 ? "available"
            : scope.All && kind != "approvals" ? "notStarted" : "emptyInScope", rows);
    }

    private sealed record ReadScope(bool All, Guid[] Branches, Guid[] Plants, bool Own, Guid UserId)
    {
        public bool Covers(Guid branch, Guid? plant, Guid? owner) =>
            All || Branches.Contains(branch) || (plant is { } id && Plants.Contains(id)) ||
            (Own && owner == UserId);
    }

    private sealed class Source
    {
        public Guid Id { get; init; }
        public string Label { get; init; } = "";
        public string Status { get; init; } = "";
        public DateTimeOffset At { get; init; }
        public Guid? Branch { get; init; }
        public Guid? Plant { get; init; }
        public Guid? Owner { get; init; }
        public Guid? Parent { get; init; }
    }
}
