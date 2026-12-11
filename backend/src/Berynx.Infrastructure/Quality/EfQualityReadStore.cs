using Berynx.Application.Common;
using Berynx.Application.Quality;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;
using Berynx.Domain.Masters;
using Berynx.Domain.Quality;
using Berynx.Domain.Quality.Policies;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Quality;

public sealed class EfQualityReadStore(BerynxDbContext db, ITenantModuleAccess access) : IQualityReadStore
{
    public async Task<IReadOnlyList<object>> ListTripOptionsAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = ScopeTrips(db.Set<M08Trip>().AsNoTracking().Where(x => x.Status == "Completed"), scopes, actorUserId);
        return await (from trip in query
                      join pour in db.Set<M08Pour>().AsNoTracking()
                          on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
                      orderby trip.CompletedAt descending
                      select (object)new
                      {
                          trip.TripId, trip.Number, trip.PourId, trip.BranchId, trip.PlantId, trip.CompletedAt, trip.DeliveredQuantity,
                          pour.SalesOrderId, pour.SalesOrderLineId, pour.SiteId, pour.ProductId, pour.ProductNameSnapshot, pour.CustomerNameSnapshot, pour.SiteNameSnapshot
                      })
            .Take(250).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<object>> ListSamplesAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var rows = await ScopeSamples(db, db.Set<M19QualitySample>().AsNoTracking(), scopes, actorUserId)
            .OrderByDescending(x => x.CastAt).Take(250).ToListAsync(ct);
        var ids = rows.Select(x => x.SampleId).ToArray();
        var tests = await db.Set<M19QualityTest>().AsNoTracking()
            .Where(x => ids.Contains(x.SampleId)).OrderBy(x => x.TestAgeDays).ToListAsync(ct);
        return rows.Select(s => (object)new
        {
            s.SampleId, s.SampleNumber, s.BranchId, s.TripId, s.PourId, s.SalesOrderId,
            s.SalesOrderLineId, s.SiteId, s.ProductId, s.MaterialType, s.GradeSnapshot, s.CastAt, s.CubeCount, s.OwnerUserId, s.Status, s.Version,
            tests = tests.Where(t => t.SampleId == s.SampleId)
        }).ToList();
    }

    public async Task<IReadOnlyList<object>> ListCriteriaAsync(CancellationToken ct)
        => await db.Set<M19QualityCriteria>().AsNoTracking()
            .OrderBy(x => x.MaterialType).ThenBy(x => x.Grade)
            .ThenBy(x => x.TestAgeDays).ThenByDescending(x => x.EffectiveFrom)
            .Select(x => (object)new
            {
                x.CriteriaId, x.MaterialType, x.Grade, x.TestAgeDays, x.MinimumStrengthMpa,
                x.StandardReference, x.EffectiveFrom, x.EffectiveUntil, x.ChangeReason, x.CreatedAt, x.Version
            })
            .ToListAsync(ct);

    public async Task<IReadOnlyList<object>> ListDisputesAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var rows = await ScopeDisputes(db, db.Set<M19Dispute>().AsNoTracking(), scopes, actorUserId)
            .OrderByDescending(x => x.OpenedAt).Take(250).ToListAsync(ct);
        var ids = rows.Select(x => x.DisputeId).ToArray();
        var invoices = await db.Set<M19DisputeInvoice>().AsNoTracking().Where(x => ids.Contains(x.DisputeId)).ToListAsync(ct);
        var evidence = await db.Set<M19DisputeEvidence>().AsNoTracking().Where(x => ids.Contains(x.DisputeId)).ToListAsync(ct);
        return rows.Select(x => (object)new
        {
            x.DisputeId, x.BranchId, x.CustomerPartyId, x.SupplierPartyId, x.SiteId, x.SalesOrderId,
            x.TripId, x.ChallanId, x.SampleId, x.Type, x.Description, x.OwnerUserId, x.Status, x.Resolution, x.OpenedAt, x.UpdatedAt, x.Version,
            invoiceIds = invoices.Where(i => i.DisputeId == x.DisputeId).Select(i => i.InvoiceId),
            evidenceDocumentIds = evidence.Where(i => i.DisputeId == x.DisputeId).Select(i => i.DocumentId)
        }).ToList();
    }

    public async Task<ApplicationResult> GetDisputeHistoryAsync(Guid actorUserId, Guid disputeId, CancellationToken ct)
    {
        var row = await db.Set<M19Dispute>().AsNoTracking().SingleOrDefaultAsync(x => x.DisputeId == disputeId, ct);
        if (row is null || !await access.CanAccess("M19", actorUserId, "m19.disputes.view", row.BranchId, null, row.OwnerUserId, ct))
            return ApplicationResult.NotFound();
        var events = await db.Set<M19QualityEvent>().AsNoTracking()
            .Where(x => x.EntityType == "Dispute" && x.EntityId == disputeId)
            .OrderBy(x => x.OccurredAt)
            .Select(x => new { x.EventId, x.ActorUserId, x.EventType, x.DetailJson, x.OccurredAt })
            .ToListAsync(ct);
        return ApplicationResult.Ok(events);
    }

    public async Task<ApplicationResult> GetSampleHistoryAsync(Guid actorUserId, Guid sampleId, CancellationToken ct)
    {
        var row = await db.Set<M19QualitySample>().AsNoTracking().SingleOrDefaultAsync(x => x.SampleId == sampleId, ct);
        if (row is null || !await access.CanAccess("M19", actorUserId, "m19.samples.view", row.BranchId, null, row.OwnerUserId, ct))
            return ApplicationResult.NotFound();
        var sampleEvents = db.Set<M19QualityEvent>().AsNoTracking().Where(x => x.EntityType == "Sample" && x.EntityId == sampleId);
        var testEvents = db.Set<M19QualityTest>().AsNoTracking().Where(x => x.SampleId == sampleId).Select(x => x.TestId).ToArray();
        var events = await sampleEvents.ToListAsync(ct);
        if (testEvents.Length > 0)
            events.AddRange(await db.Set<M19QualityEvent>().AsNoTracking().Where(x => x.EntityType == "Test" && testEvents.Contains(x.EntityId)).ToListAsync(ct));
        return ApplicationResult.Ok(events.OrderBy(x => x.OccurredAt)
            .Select(x => new { x.EventId, x.EntityType, x.EntityId, x.ActorUserId, x.EventType, x.DetailJson, x.OccurredAt }));
    }

    public async Task<object> GetQualityReportAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var samples = await ScopeSamples(db, db.Set<M19QualitySample>().AsNoTracking(), scopes, actorUserId).ToListAsync(ct);
        var ids = samples.Select(x => x.SampleId).ToArray();
        var tests = await db.Set<M19QualityTest>().AsNoTracking().Where(x => ids.Contains(x.SampleId)).ToListAsync(ct);
        var disputes = await ScopeDisputes(db, db.Set<M19Dispute>().AsNoTracking(), scopes, actorUserId).ToListAsync(ct);
        var measured = tests.Where(x => x.Outcome is QualityPolicy.Pass or QualityPolicy.Fail).ToArray();
        var plantSummary = await (from sample in db.Set<M19QualitySample>().AsNoTracking()
                                  join trip in db.Set<M08Trip>().AsNoTracking() on new { sample.TenantId, sample.TripId } equals new { trip.TenantId, trip.TripId }
                                  join plant in db.Set<M03Plant>().AsNoTracking() on new { trip.TenantId, trip.PlantId } equals new { plant.TenantId, PlantId = (Guid?)plant.PlantId } into plants
                                  from plant in plants.DefaultIfEmpty()
                                  where ids.Contains(sample.SampleId)
                                  group sample by new { trip.PlantId, PlantName = plant == null ? "Unassigned" : plant.Name } into groupRows
                                  select new { groupRows.Key.PlantId, groupRows.Key.PlantName, sampleCount = groupRows.Count() }).ToListAsync(ct);
        var customerSummary = await (from sample in db.Set<M19QualitySample>().AsNoTracking()
                                     join order in db.Set<M06SalesOrder>().AsNoTracking() on new { sample.TenantId, sample.SalesOrderId } equals new { order.TenantId, order.SalesOrderId }
                                     join party in db.Set<M03Party>().AsNoTracking() on new { order.TenantId, PartyId = order.CustomerPartyId } equals new { party.TenantId, party.PartyId }
                                     where ids.Contains(sample.SampleId)
                                     group sample by new { order.CustomerPartyId, party.LegalName } into groupRows
                                     select new { groupRows.Key.CustomerPartyId, customerName = groupRows.Key.LegalName, sampleCount = groupRows.Count() }).ToListAsync(ct);
        return new
        {
            sampleCount = samples.Count,
            dueOrOverdueTests = tests.Count(x => x.Status == QualityPolicy.Scheduled && x.DueAt <= DateTimeOffset.UtcNow),
            reviewRequired = tests.Count(x => x.Status == QualityPolicy.ReviewRequired || x.Outcome == QualityPolicy.ReviewRequired),
            passCount = measured.Count(x => x.Outcome == QualityPolicy.Pass),
            failCount = measured.Count(x => x.Outcome == QualityPolicy.Fail),
            passPercent = measured.Length == 0 ? (decimal?)null : decimal.Round(measured.Count(x => x.Outcome == QualityPolicy.Pass) * 100m / measured.Length, 2),
            openDisputes = disputes.Count(x => QualityPolicy.IsActiveDispute(x.Status)),
            closedDisputes = disputes.Count(x => x.Status is "Resolved" or "Rejected"),
            byPlant = plantSummary,
            byCustomer = customerSummary,
            generatedAt = DateTimeOffset.UtcNow
        };
    }

    internal static IQueryable<M08Trip> ScopeTrips(IQueryable<M08Trip> query,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid userId)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return query.Where(x => branches.Contains(x.BranchId) || own && x.CreatedByUserId == userId ||
            x.PlantId.HasValue && plants.Contains(x.PlantId.Value));
    }

    internal static IQueryable<M19QualitySample> ScopeSamples(BerynxDbContext db, IQueryable<M19QualitySample> query,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid userId)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return query.Where(x => branches.Contains(x.BranchId) || own && x.OwnerUserId == userId ||
            plants.Length > 0 && db.Set<M08Trip>().Any(t => t.TripId == x.TripId && t.PlantId.HasValue && plants.Contains(t.PlantId.Value)));
    }

    internal static IQueryable<M19Dispute> ScopeDisputes(BerynxDbContext db, IQueryable<M19Dispute> query,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid userId)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return query.Where(x => branches.Contains(x.BranchId) || own && x.OwnerUserId == userId ||
            plants.Length > 0 && x.TripId.HasValue && db.Set<M08Trip>().Any(t => t.TripId == x.TripId && t.PlantId.HasValue && plants.Contains(t.PlantId.Value)));
    }
}
