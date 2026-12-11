using Berynx.Application.Delivery;
using Berynx.Application.Documents;
using Berynx.Domain.Delivery;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Delivery;

public sealed class EfDeliveryReadStore(
    BerynxDbContext db,
    IM08SecureEvidenceProvider evidenceProvider,
    IM18DocumentService documents) : IDeliveryReadStore
{
    public async Task<object> GetDispatchBoardAsync(
        Guid actorUserId, DateOnly? date, Guid? plantId, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = start.AddDays(1);
        var query = db.Set<M08Pour>().AsNoTracking()
            .Where(x => x.WindowStart >= start && x.WindowStart < end);
        if (plantId is { } plant) query = query.Where(x => x.PlantId == plant);
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x => own && x.CreatedByUserId == actorUserId ||
                                     branches.Contains(x.BranchId) ||
                                     x.PlantId != null && plants.Contains(x.PlantId.Value));
        }
        var pours = await query.OrderBy(x => x.WindowStart)
            .Select(x => new
            {
                x.PourId, x.ScheduleId, x.SalesOrderId, x.SalesOrderLineId,
                x.BranchId, x.PlantId, x.ProductNameSnapshot, x.CustomerNameSnapshot,
                x.SiteNameSnapshot, x.WindowStart, x.WindowEnd, x.ScheduledQuantity,
                x.DeliveredQuantity, x.ReturnedQuantity, x.Status, x.Version
            }).ToListAsync(ct);
        var pourIds = pours.Select(x => x.PourId).ToArray();
        var trips = await db.Set<M08Trip>().AsNoTracking()
            .Where(x => pourIds.Contains(x.PourId))
            .Select(x => new
            {
                x.TripId, x.PourId, x.Number, x.Status, x.VehicleId, x.DriverId, x.SupplierCarrierReference,
                x.PlannedQuantity, x.LoadedQuantity, x.DeliveredQuantity, x.ReturnedQuantity,
                x.LoadedAt, x.DispatchedAt, x.ArrivedAt, x.CompletedAt, x.EvidenceState, x.Version
            }).ToListAsync(ct);

        var unscheduledQuery =
            from schedule in db.Set<M06DeliverySchedule>().AsNoTracking()
            join order in db.Set<M06SalesOrder>().AsNoTracking()
                on new { schedule.TenantId, schedule.SalesOrderId } equals new { order.TenantId, order.SalesOrderId }
            where schedule.DeliveryDate == day && schedule.Status == "Planned" &&
                  !db.Set<M08Pour>().Any(p => p.ScheduleId == schedule.ScheduleId)
            select new
            {
                schedule.ScheduleId, schedule.SalesOrderId, schedule.SalesOrderLineId,
                schedule.ProductId, schedule.SiteId, schedule.PreferredPlantId,
                schedule.DeliveryDate, schedule.TimeWindow, schedule.Quantity,
                order.BranchId, order.SalesOwnerUserId, order.Number,
                order.CustomerNameSnapshot
            };
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            unscheduledQuery = unscheduledQuery.Where(x =>
                own && x.SalesOwnerUserId == actorUserId ||
                x.BranchId != null && branches.Contains(x.BranchId.Value) ||
                x.PreferredPlantId != null && plants.Contains(x.PreferredPlantId.Value));
        }
        if (plantId is { } filterPlant)
            unscheduledQuery = unscheduledQuery.Where(x => x.PreferredPlantId == filterPlant);
        if (branchId is { } filterBranch)
            unscheduledQuery = unscheduledQuery.Where(x => x.BranchId == filterBranch);
        var unscheduled = await unscheduledQuery.OrderBy(x => x.DeliveryDate)
            .Select(x => new
            {
                x.ScheduleId, x.SalesOrderId, x.SalesOrderLineId, x.ProductId,
                x.SiteId, x.PreferredPlantId, x.DeliveryDate, x.TimeWindow, x.Quantity,
                x.BranchId, x.Number, x.CustomerNameSnapshot
            }).ToListAsync(ct);

        return new
        {
            date = day,
            unscheduled,
            pours = pours.Select(p => new { pour = p, trips = trips.Where(t => t.PourId == p.PourId) }),
            totals = new
            {
                scheduled = pours.Sum(x => x.ScheduledQuantity),
                delivered = pours.Sum(x => x.DeliveredQuantity),
                pending = pours.Sum(x => Math.Max(0m, x.ScheduledQuantity - x.DeliveredQuantity))
            },
            refreshAfterSeconds = 30,
            creditRecheckState = "M03 transaction-backed outstanding/overdue facts are not available in this build."
        };
    }

    public Task<DeliveryPourScopeContext?> GetPourScopeAsync(Guid pourId, CancellationToken ct) =>
        db.Set<M08Pour>().AsNoTracking()
            .Where(x => x.PourId == pourId)
            .Select(x => new DeliveryPourScopeContext(x.BranchId, x.PlantId, x.CreatedByUserId))
            .SingleOrDefaultAsync(ct);

    public async Task<object?> GetPourDetailAsync(Guid pourId, bool canViewCost, CancellationToken ct)
    {
        var pour = await db.Set<M08Pour>().AsNoTracking().SingleOrDefaultAsync(x => x.PourId == pourId, ct);
        if (pour is null) return null;

        var trips = await db.Set<M08Trip>().AsNoTracking().Where(x => x.PourId == pourId)
            .OrderBy(x => x.Number).ToListAsync(ct);
        var events = await (from evt in db.Set<M08TripEvent>().AsNoTracking()
                            join trip in db.Set<M08Trip>().AsNoTracking()
                                on new { evt.TenantId, evt.TripId } equals new { trip.TenantId, trip.TripId }
                            where trip.PourId == pourId
                            orderby evt.ReceivedAt
                            select evt).ToListAsync(ct);
        var publicTrips = trips.Select(t => new
        {
            t.TripId, t.Number, t.Status, t.VehicleId, t.DriverId, t.SupplierCarrierReference,
            t.PlannedQuantity, t.LoadedQuantity, t.DeliveredQuantity, t.ReturnedQuantity,
            t.BatchSlipNumber, t.LoadedAt, t.DispatchedAt, t.ArrivedAt,
            t.UnloadingStartedAt, t.CompletedAt, t.ReceiverName, t.ReceiverMobile,
            t.SignatureReference, t.PhotoReference, t.EvidenceState, t.ReceiverVerifiedAt,
            t.ReceiverVerifiedByUserId, t.EvidenceDecisionReason,
            purchaseCost = canViewCost ? t.PurchaseCostSnapshot : null,
            t.WaitingMinutes, waitingCharge = canViewCost ? t.WaitingCharge : (decimal?)null,
            partLoadCharge = canViewCost ? t.PartLoadCharge : (decimal?)null,
            t.Version
        }).ToList();
        return new { pour, trips = publicTrips, events };
    }

    public Task<DeliveryTripScopeContext?> GetTripScopeAsync(Guid tripId, CancellationToken ct) =>
        db.Set<M08Trip>().AsNoTracking()
            .Where(x => x.TripId == tripId)
            .Select(x => new DeliveryTripScopeContext(x.BranchId, x.PlantId, x.CreatedByUserId))
            .SingleOrDefaultAsync(ct);

    public async Task<object> GetPendingEvidenceAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M08Trip>().AsNoTracking()
            .Where(x => x.Status == "Completed" && x.EvidenceState == "Submitted");
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x => own && x.CreatedByUserId == actorUserId ||
                                     branches.Contains(x.BranchId) ||
                                     x.PlantId != null && plants.Contains(x.PlantId.Value));
        }
        var items = await query.OrderBy(x => x.CompletedAt)
            .Select(x => new
            {
                x.TripId, x.Number, x.PourId, x.BranchId, x.PlantId, x.Status,
                x.CompletedAt, x.DeliveredQuantity, x.ReceiverName, x.ReceiverMobile,
                x.SignatureReference, x.PhotoReference, x.EvidenceState, x.Version
            }).ToListAsync(ct);
        return new { items, total = items.Count };
    }

    public async Task<object?> GetEvidenceReviewAsync(Guid tripId, CancellationToken ct)
    {
        var trip = await db.Set<M08Trip>().AsNoTracking().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null) return null;

        var referencesValid = M08SecureEvidenceReviewRules.TryParseAssetIds(
            trip.SignatureReference, trip.PhotoReference, out var assetIds);
        var evidence = referencesValid
            ? await evidenceProvider.GetForReviewAsync(trip.TenantId, trip.TripId, assetIds, ct)
            : new M08SecureEvidenceReviewResult(false, [], "Evidence references are missing or invalid.");
        var history = await db.Set<M08TripEvent>().AsNoTracking()
            .Where(x => x.TripId == tripId &&
                (x.EventType == "Receiver evidence verified" || x.EventType == "Receiver evidence rejected" ||
                 x.EventType == "Receiver evidence resubmitted"))
            .OrderBy(x => x.ReceivedAt)
            .Select(x => new { x.ActorUserId, x.EventType, x.DetailJson, x.ReceivedAt })
            .ToListAsync(ct);
        return new
        {
            trip.TripId, trip.Number, trip.Status, trip.Version, trip.CompletedAt,
            trip.DeliveredQuantity, trip.ReceiverName, trip.ReceiverMobile,
            trip.SignatureReference, trip.PhotoReference, trip.EvidenceState,
            trip.ReceiverVerifiedByUserId, trip.ReceiverVerifiedAt, trip.EvidenceDecisionReason,
            canReview = M08Rules.CanReviewReceiverEvidence(trip),
            canVerify = M08Rules.CanReviewReceiverEvidence(trip) &&
                M08SecureEvidenceReviewRules.IsReviewable(trip.TenantId, trip.TripId, trip.SignatureReference, trip.PhotoReference, evidence),
            attachmentServiceAvailable = evidence.IsAvailable,
            attachmentBlocker = evidence.IsAvailable ? null : evidence.Detail,
            assets = M08SecureEvidenceReviewRules.IsReviewable(trip.TenantId, trip.TripId, trip.SignatureReference, trip.PhotoReference, evidence) ? evidence.Assets : [],
            history
        };
    }

    public Task<M18DocumentContent?> OpenEvidenceForReviewAsync(
        Guid tripId, Guid documentId, Guid actorUserId, bool download, CancellationToken ct) =>
        documents.OpenForReviewAsync(tripId, documentId, actorUserId, download, ct);
}
