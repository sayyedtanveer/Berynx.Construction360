using Berynx.Application.Common;
using Berynx.Domain.Delivery;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementWriteStore
{
    public async Task<ApplicationResult> ListDirectSiteReceiptOptions(Guid actorId, Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().AsNoTracking().SingleOrDefaultAsync(x => x.PurchaseOrderId == orderId, ct);
        if (order is null || !await MayReceiveAtSite(actorId, order, ct) ||
            !await access.CanAccess("M07", actorId, "m07.goods_receipts.create", order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        var loads = await ArrivedSupplierLoads(order, null).OrderBy(x => x.ArrivedAt).ThenBy(x => x.TripId).ToListAsync(ct);
        var rows = new List<object>();
        foreach (var load in loads)
            if (await MayReadArrival(actorId, load, ct))
                rows.Add(new { load.TripId, load.Number, load.PurchaseOrderLineId, load.LoadedQuantity, load.ArrivedAt });
        return ApplicationResult.Ok(new { rows });
    }

    private Task<bool> MayReceiveAtSite(Guid actorId, M07PurchaseOrder order, CancellationToken ct) =>
        access.CanAccess("M07", actorId, "m07.goods_receipts.direct_site", order.BranchId, null, order.CreatedByUserId, ct);

    private Task<bool> MayReadArrival(Guid actorId, ArrivedSupplierLoad load, CancellationToken ct) =>
        access.CanAccess("M08", actorId, "m08.dispatch.view", load.BranchId, load.PlantId, load.TripOwnerId, ct, write: false);

    private async Task<ArrivedSupplierLoad?> FindUnreceivedLoad(M07PurchaseOrder order, Guid tripId, Guid actorId,
        CancellationToken ct, Guid? existingReceiptId = null)
    {
        var load = await ArrivedSupplierLoads(order, existingReceiptId).SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        return load is not null && await MayReadArrival(actorId, load, ct) ? load : null;
    }

    private IQueryable<ArrivedSupplierLoad> ArrivedSupplierLoads(M07PurchaseOrder order, Guid? existingReceiptId) =>
        from trip in db.Set<M08Trip>().AsNoTracking()
        join pour in db.Set<M08Pour>().AsNoTracking()
            on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
        join line in db.Set<M07PurchaseOrderLine>().AsNoTracking()
            on new { trip.TenantId, Id = trip.SupplierPurchaseOrderLineId }
            equals new { line.TenantId, Id = (Guid?)line.PurchaseOrderLineId }
        where line.PurchaseOrderId == order.PurchaseOrderId && trip.BranchId == order.BranchId &&
            order.SourceSalesOrderId != null && pour.SalesOrderId == order.SourceSalesOrderId &&
            order.SiteId != null && pour.SiteId == order.SiteId && line.SourceSalesOrderLineId == pour.SalesOrderLineId &&
            trip.ArrivedAt != null && trip.LoadedQuantity > 0 &&
            (trip.Status == "At site" || trip.Status == "Unloading" || trip.Status == "Completed" || trip.Status == "Rejected" || trip.Status == "Returned") &&
            !db.Set<M07GoodsReceipt>().Any(r => r.TenantId == trip.TenantId && r.DirectSiteTripId == trip.TripId &&
                r.Status != "Cancelled" && r.GoodsReceiptId != existingReceiptId)
        select new ArrivedSupplierLoad
        {
            TripId = trip.TripId, Number = trip.Number, BranchId = trip.BranchId, PlantId = trip.PlantId,
            TripOwnerId = trip.CreatedByUserId, PurchaseOrderLineId = line.PurchaseOrderLineId,
            LoadedQuantity = trip.LoadedQuantity, ArrivedAt = trip.ArrivedAt!.Value
        };

    private static string ReceiptReferenceKey(string? reference) => (reference ?? "").Trim().ToUpperInvariant();

    private static DateOnly SiteReceiptDate(DateTimeOffset at, string timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, TimeZoneInfo.FindSystemTimeZoneById(timeZone)).DateTime);

    private sealed class ArrivedSupplierLoad
    {
        public Guid TripId { get; init; }
        public required string Number { get; init; }
        public Guid PurchaseOrderLineId { get; init; }
        public Guid BranchId { get; init; }
        public Guid? PlantId { get; init; }
        public Guid TripOwnerId { get; init; }
        public decimal LoadedQuantity { get; init; }
        public DateTimeOffset ArrivedAt { get; init; }
    }
}
