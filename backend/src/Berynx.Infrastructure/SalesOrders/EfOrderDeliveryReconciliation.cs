using Berynx.Application.SalesOrders;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Documents;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Invoicing;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.SalesOrders;

public sealed partial class EfOrderOverviewReadStore
{
    private async Task<DeliveryReconciliation> ReadDeliveryAsync(Guid tenant, Guid orderId, Guid userId,
        IReadOnlyList<OrderOverviewQuantity> lines, CancellationToken ct)
    {
        var dispatch = await ReadScopeAsync("M08", "m08.dispatch.view", userId, ct);
        var challan = await ReadScopeAsync("M09", "m09.challans.view", userId, ct);
        var review = await ReadScopeAsync("M08", "m08.evidence.review", userId, ct);
        var documents = await ReadScopeAsync("M18", "m18.documents.view", userId, ct);
        var transcript = from trip in db.Set<M08Trip>().AsNoTracking()
                         join pour in db.Set<M08Pour>().AsNoTracking()
                            on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
                         join line in db.Set<M06SalesOrderLine>().AsNoTracking()
                            on new { pour.TenantId, LineId = pour.SalesOrderLineId } equals new { line.TenantId, line.LineId }
                         where trip.TenantId == tenant && pour.SalesOrderId == orderId &&
                               line.SalesOrderId == orderId && trip.BranchId == pour.BranchId
                         select new { Trip = trip, line.LineId, line.UnitCode,
                             PourPlant = pour.PlantId, PourOwner = pour.CreatedByUserId };
        var verified = BillableChallansQuery.Verified(db)
            .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId && x.Status == "Delivered");
        var schedules = await ReadScopeAsync("M06", "m06.orders.view", userId, ct);
        var scheduled = !schedules.All ? null : await db.Set<M06DeliverySchedule>().AsNoTracking()
            .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId &&
                (x.Status == "Planned" || x.Status == "Released"))
            .GroupBy(x => x.SalesOrderLineId)
            .Select(x => new { Line = x.Key, Quantity = x.Sum(s => s.Quantity) })
            .ToDictionaryAsync(x => x.Line, x => x.Quantity, ct);

        var rollups = dispatch.All
            ? await transcript.GroupBy(x => x.LineId)
                .Select(x => new
                {
                    Line = x.Key,
                    Loaded = x.Sum(t => t.Trip.LoadedAt != null ? t.Trip.LoadedQuantity : 0m),
                    Dispatched = x.Sum(t => t.Trip.DispatchedAt != null ? t.Trip.LoadedQuantity : 0m),
                    Arrived = x.Sum(t => t.Trip.ArrivedAt != null ? t.Trip.LoadedQuantity : 0m),
                    Reported = x.Sum(t => t.Trip.CompletedAt != null ? t.Trip.DeliveredQuantity : 0m),
                    Returned = x.Sum(t => t.Trip.CompletedAt != null ? t.Trip.ReturnedQuantity : 0m)
                }).ToDictionaryAsync(x => x.Line, ct)
            : null;
        var challaned = challan.All
            ? await db.Set<M09DeliveryChallan>().AsNoTracking()
                .Where(x => x.TenantId == tenant && x.SalesOrderId == orderId && x.Status != "Cancelled")
                .GroupBy(x => new { x.SalesOrderLineId, x.UnitCodeSnapshot })
                .Select(x => new { x.Key, Quantity = x.Sum(c => c.DeliveredQuantity) })
                .ToDictionaryAsync(x => (x.Key.SalesOrderLineId, x.Key.UnitCodeSnapshot), x => x.Quantity, ct)
            : null;

        var lineResults = lines.Select(line =>
        {
            var activity = rollups?.GetValueOrDefault(line.LineId);
            decimal? dispatched = dispatch.All ? activity?.Dispatched ?? 0m : null;
            return new DeliveryReconciliationLine(line.LineId, line.Product, line.Unit, line.Ordered,
                scheduled?.GetValueOrDefault(line.LineId),
                dispatch.All ? activity?.Loaded ?? 0m : null, dispatched,
                dispatch.All ? activity?.Arrived ?? 0m : null, dispatch.All ? activity?.Reported ?? 0m : null,
                line.Accepted, dispatch.All ? activity?.Returned ?? 0m : null,
                GetQuantity(challaned, line.LineId, line.Unit), line.PostedInvoiceQuantity,
                DeliveryReconciliationQuantities.NotDispatched(line.Ordered, dispatched),
                DeliveryReconciliationQuantities.DispatchedNotAccepted(dispatched, line.Accepted),
                DeliveryReconciliationQuantities.AboveOrdered(line.Ordered, dispatched));
        }).ToArray();

        var visible = dispatch.All ? transcript : transcript.Where(x =>
            dispatch.Branches.Contains(x.Trip.BranchId) ||
            x.PourPlant.HasValue && dispatch.Plants.Contains(x.PourPlant.Value) ||
            dispatch.Own && x.PourOwner == userId);
        var candidates = await visible.OrderByDescending(x => x.Trip.CreatedAt).ThenBy(x => x.Trip.TripId)
            .Take(Limit + 1)
            .Select(x => new
            {
                x.UnitCode, x.LineId, x.Trip.TripId, x.Trip.PourId, x.Trip.Number, x.Trip.Status,
                x.Trip.BranchId, x.Trip.PlantId, x.Trip.CreatedByUserId, x.Trip.LoadedAt,
                x.Trip.LoadedQuantity, x.Trip.DispatchedAt, x.Trip.ArrivedAt, x.Trip.CompletedAt,
                x.Trip.DeliveredQuantity, x.Trip.ReturnedQuantity, x.Trip.ReceiverVerifiedAt,
                x.Trip.EvidenceState, x.Trip.ExceptionType, x.Trip.ExceptionReason,
                x.Trip.SignatureReference, x.Trip.PhotoReference
            }).ToArrayAsync(ct);
        var page = candidates.Take(Limit).ToArray();
        var tripIds = page.Select(x => x.TripId).ToArray();
        var verifiedByTrip = await verified.Where(x => tripIds.Contains(x.TripId))
            .Select(x => new { x.TripId, x.UnitCodeSnapshot, x.DeliveredQuantity })
            .ToDictionaryAsync(x => x.TripId, ct);
        var recordedActions = await db.Set<M08TripEvent>().AsNoTracking()
            .Where(evt => evt.TenantId == tenant && tripIds.Contains(evt.TripId) && evt.EventType == "Completed")
            .OrderByDescending(evt => evt.ReceivedAt).ThenByDescending(evt => evt.EventId)
            .Select(evt => new { evt.TripId, evt.ActorUserId, evt.ReceivedAt }).ToListAsync(ct);
        var completedBy = recordedActions.GroupBy(x => x.TripId).ToDictionary(x => x.Key, x => x.First());
        var documentIds = page.Where(t => review.Covers(t.BranchId, t.PlantId, t.CreatedByUserId) &&
                documents.Covers(t.BranchId, t.PlantId, t.CreatedByUserId))
            .SelectMany(t => new[] { t.SignatureReference, t.PhotoReference })
            .Where(id => Guid.TryParse(id, out _)).Select(id => Guid.Parse(id!)).Distinct().ToArray();
        var stored = documentIds.Length == 0 ? [] : await db.Set<M18Document>().AsNoTracking()
            .Where(x => x.TenantId == tenant && documentIds.Contains(x.DocumentId) &&
                x.IsCurrent && x.ScanStatus == "Clean" && x.StorageStatus == "Available")
            .Select(x => new { x.DocumentId, x.TripId, x.BranchId, x.Purpose }).ToArrayAsync(ct);

        var results = page.Select(trip =>
        {
            var canReview = review.Covers(trip.BranchId, trip.PlantId, trip.CreatedByUserId);
            var canReadProof = canReview && documents.Covers(trip.BranchId, trip.PlantId, trip.CreatedByUserId);
            var proof = verifiedByTrip.GetValueOrDefault(trip.TripId);
            var canViewChallan = challan.Covers(trip.BranchId, null, null);
            var isVerified = canViewChallan && proof?.UnitCodeSnapshot == trip.UnitCode;
            var recorded = canReview && !string.IsNullOrEmpty(trip.ExceptionType)
                ? completedBy.GetValueOrDefault(trip.TripId) : null;
            var evidence = canReadProof ? stored.Where(x => x.TripId == trip.TripId && x.BranchId == trip.BranchId)
                .Select(x => new DeliveryReconciliationEvidence(x.DocumentId, x.Purpose)).ToArray() : [];
            return new DeliveryReconciliationTrip(trip.TripId, trip.PourId, trip.Number, trip.Status, trip.UnitCode,
                trip.LoadedAt.HasValue ? trip.LoadedQuantity : null, trip.DispatchedAt, trip.ArrivedAt,
                trip.CompletedAt, trip.CompletedAt.HasValue ? trip.DeliveredQuantity : null,
                trip.CompletedAt.HasValue ? trip.ReturnedQuantity : null, isVerified ? proof?.DeliveredQuantity : null,
                isVerified ? "Verified" : !canViewChallan ? null : trip.CompletedAt.HasValue ? "Unverified" : null,
                isVerified ? trip.ReceiverVerifiedAt : null, canReview ? trip.ExceptionType : null,
                recorded?.ActorUserId, recorded?.ReceivedAt,
                canReview ? trip.ExceptionReason : null, evidence);
        }).ToArray();
        return new(lineResults, results, candidates.Length > Limit);
    }
}
