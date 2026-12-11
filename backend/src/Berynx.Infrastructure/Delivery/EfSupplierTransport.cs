using Berynx.Application.Common;
using Berynx.Domain.Delivery;
using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Delivery;

public sealed partial class EfDeliveryWriteStore
{
    public async Task<ApplicationResult> ListSupplierTransportOptions(Guid actorId, Guid pourId, CancellationToken ct)
    {
        var pour = await db.Set<M08Pour>().AsNoTracking().SingleOrDefaultAsync(x => x.PourId == pourId, ct);
        if (pour is null || !await MayPlanSupplierTransport(actorId, pour, ct)) return ApplicationResult.NotFound();

        var eligible = await SupplierCommitments(pour).Where(x => x.AvailableQuantity > 0)
            .OrderBy(x => x.Number).ThenBy(x => x.PurchaseOrderLineId).ToListAsync(ct);
        var rows = new List<object>();
        foreach (var line in eligible)
            if (await MayReadCommitment(actorId, pour, line.OrderOwnerId, ct))
                rows.Add(new { line.PurchaseOrderLineId, line.Number, line.SupplierName, line.AvailableQuantity, line.UnitCode });
        return ApplicationResult.Ok(new { rows });
    }

    private async Task<bool> MayPlanSupplierTransport(Guid actorId, M08Pour pour, CancellationToken ct) =>
        await access.CanAccess("M08", actorId, "m08.trips.plan", pour.BranchId, pour.PlantId, pour.CreatedByUserId, ct) &&
        await access.CanAccess("M08", actorId, "m08.trips.supplier_transport", pour.BranchId, pour.PlantId, pour.CreatedByUserId, ct);

    private Task<bool> MayReadCommitment(Guid actorId, M08Pour pour, Guid ownerId, CancellationToken ct) =>
        access.CanAccess("M07", actorId, "m07.purchase_orders.view", pour.BranchId, pour.PlantId, ownerId, ct, write: false);

    private IQueryable<SupplierCommitment> SupplierCommitments(M08Pour pour) =>
        from purchase in db.Set<M07PurchaseOrderLine>().AsNoTracking()
        join order in db.Set<M07PurchaseOrder>().AsNoTracking()
            on new { purchase.TenantId, purchase.PurchaseOrderId } equals new { order.TenantId, order.PurchaseOrderId }
        join salesLine in db.Set<M06SalesOrderLine>().AsNoTracking()
            on new { purchase.TenantId, LineId = purchase.SourceSalesOrderLineId }
            equals new { salesLine.TenantId, LineId = (Guid?)salesLine.LineId }
        join plant in db.Set<M03Plant>().AsNoTracking()
            on new { order.TenantId, order.SupplierPartyId } equals new { plant.TenantId, plant.SupplierPartyId }
        where order.BranchId == pour.BranchId && order.SourceSalesOrderId == pour.SalesOrderId &&
            pour.SiteId != null && order.SiteId == pour.SiteId && (order.Status == "Sent" || order.Status == "Partially received") &&
            order.ApprovalRequestId != null && purchase.SourceSalesOrderLineId == pour.SalesOrderLineId &&
            purchase.ProductId == pour.ProductId && purchase.UnitCode == salesLine.UnitCode &&
            plant.PlantId == pour.PlantId && plant.IsActive && (plant.BranchId == null || plant.BranchId == pour.BranchId) &&
            db.Set<M07Activity>().Any(e => e.TenantId == order.TenantId && e.EntityType == "PurchaseOrder" &&
                e.EntityId == order.PurchaseOrderId && e.Action == "Supplier acknowledgement recorded" &&
                EF.Functions.JsonExists(e.DetailJson, "acknowledgement") &&
                !EF.Functions.JsonContains(e.DetailJson, """{"acknowledgement":null}""") &&
                !EF.Functions.JsonContains(e.DetailJson, """{"acknowledgement":""}"""))
        select new SupplierCommitment
        {
            PurchaseOrderLineId = purchase.PurchaseOrderLineId, OrderOwnerId = order.CreatedByUserId,
            Number = order.Number, SupplierName = order.SupplierNameSnapshot, UnitCode = purchase.UnitCode,
            AvailableQuantity = purchase.OrderedQuantity - purchase.ReceivedQuantity -
                db.Set<M08Trip>().Where(t => t.TenantId == purchase.TenantId && t.SupplierPurchaseOrderLineId == purchase.PurchaseOrderLineId &&
                    t.Status != "Cancelled" && t.Status != "Breakdown" && !db.Set<M07GoodsReceipt>().Any(receipt =>
                        receipt.TenantId == t.TenantId && receipt.DirectSiteTripId == t.TripId && receipt.Status == "Posted"))
                    .Sum(t => t.PlannedQuantity)
        };

    private sealed class SupplierCommitment
    {
        public Guid PurchaseOrderLineId { get; init; }
        public Guid OrderOwnerId { get; init; }
        public required string Number { get; init; }
        public required string SupplierName { get; init; }
        public required string UnitCode { get; init; }
        public decimal AvailableQuantity { get; init; }
    }
}
