using System.Data;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Quality;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Quality;
using Berynx.Domain.Quality.Policies;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Quality;

public sealed class EfQualityWriteStore(BerynxDbContext db, ITenantModuleAccess access) : IQualityWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreateSampleAsync(
        Guid tenantId, Guid actorUserId, M19CreateSampleRequest request, CancellationToken ct)
    {
        var prior = await db.Set<M19QualitySample>().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null)
            return ApplicationResult.Ok(new { prior.SampleId, prior.SampleNumber, prior.Status, prior.Version });

        var type = QualityPolicy.NormalizeMaterialType(request.MaterialType);
        var grade = QualityPolicy.NormalizeGrade(request.Grade);
        if (request.TripId == Guid.Empty || request.CubeCount is not (3 or 6) || request.CastAt > DateTimeOffset.UtcNow.AddMinutes(5))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["sample"] = ["Select a completed trip, record 3 or 6 cubes, and provide a valid cast date."]
            });

        var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == request.TripId && x.Status == "Completed", ct);
        if (trip is null) return ApplicationResult.NotFound(new { detail = "A completed tenant trip was not found." });
        if (!await access.CanAccess("M19", actorUserId, "m19.samples.create", trip.BranchId, trip.PlantId, actorUserId, ct))
            return ApplicationResult.NotFound();

        var pour = await db.Set<M08Pour>().SingleOrDefaultAsync(x => x.PourId == trip.PourId, ct);
        if (pour is null || pour.SalesOrderId == Guid.Empty || pour.SalesOrderLineId == Guid.Empty)
            return ApplicationResult.Conflict(new { detail = "The completed trip is missing its sales-order references." });
        if (!await db.Set<M06SalesOrder>().AnyAsync(x => x.SalesOrderId == pour.SalesOrderId, ct))
            return ApplicationResult.Conflict(new { detail = "The source sales order is no longer available." });

        var owner = request.OwnerUserId ?? actorUserId;
        if (!await db.Set<M02User>().AnyAsync(x => x.UserId == owner && x.Status == "Active", ct))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["ownerUserId"] = ["Choose an active tenant user."]
            });

        var castDate = DateOnly.FromDateTime(request.CastAt.UtcDateTime);
        var found = await db.Set<M19QualityCriteria>().AsNoTracking()
            .Where(x => x.IsActive && x.MaterialType == type && x.Grade == grade &&
                        x.EffectiveFrom <= castDate && (x.EffectiveUntil == null || x.EffectiveUntil >= castDate))
            .OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
        var criteria = found.GroupBy(x => x.TestAgeDays).ToDictionary(g => g.Key, g => g.First());
        var ages = type == "Concrete" ? new[] { 7, 28 } : criteria.Keys.Order().ToArray();

        var sampleId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var sample = new M19QualitySample
        {
            TenantId = tenantId, SampleId = sampleId, IdempotencyKey = request.IdempotencyKey, BranchId = trip.BranchId, TripId = trip.TripId,
            PourId = trip.PourId, SalesOrderId = pour.SalesOrderId, SalesOrderLineId = pour.SalesOrderLineId, SiteId = pour.SiteId, ProductId = pour.ProductId,
            SampleNumber = $"QS-{now:yyMMdd}-{sampleId.ToString("N")[..8].ToUpperInvariant()}", MaterialType = type, GradeSnapshot = grade,
            CastAt = request.CastAt, CubeCount = request.CubeCount, OwnerUserId = owner, CreatedAt = now, CreatedByUserId = actorUserId, UpdatedAt = now,
            Status = ages.Length == 0 || ages.Any(a => !criteria.ContainsKey(a)) ? QualityPolicy.ReviewRequired : QualityPolicy.Scheduled
        };
        db.Add(sample);

        foreach (var age in ages)
        {
            criteria.TryGetValue(age, out var rule);
            db.Add(new M19QualityTest
            {
                TenantId = tenantId, TestId = Guid.NewGuid(), SampleId = sampleId, TestAgeDays = age,
                DueAt = QualityPolicy.DueAt(request.CastAt, age), MinimumStrengthMpaSnapshot = rule?.MinimumStrengthMpa,
                AcceptanceReferenceSnapshot = rule?.StandardReference ?? "",
                Status = rule is null ? QualityPolicy.ReviewRequired : QualityPolicy.Scheduled,
                Outcome = rule is null ? QualityPolicy.ReviewRequired : "Pending", CreatedAt = now
            });
        }

        AddEvent(tenantId, actorUserId, "Sample", sampleId, "SampleRegistered",
            new { sample.SampleNumber, sample.TripId, type, grade, sample.CastAt, sample.CubeCount });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await db.Set<M19QualitySample>().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
            if (existing is not null)
                return ApplicationResult.Ok(new { existing.SampleId, existing.SampleNumber, existing.Status, existing.Version });
            return ApplicationResult.Conflict(new { detail = "Sample creation conflicted with a concurrent request. Retry with the same request key." });
        }

        return ApplicationResult.Created($"/api/v1/m19/samples/{sampleId}",
            new { sample.SampleId, sample.SampleNumber, sample.Status, sample.Version });
    }

    public async Task<ApplicationResult> RecordTestAsync(
        Guid tenantId, Guid actorUserId, Guid sampleId, int ageDays, M19RecordTestRequest request, CancellationToken ct)
    {
        var sample = await db.Set<M19QualitySample>().SingleOrDefaultAsync(x => x.SampleId == sampleId, ct);
        if (sample is null || !await access.CanAccess("M19", actorUserId, "m19.samples.result", sample.BranchId, null, sample.OwnerUserId, ct))
            return ApplicationResult.NotFound();

        var test = await db.Set<M19QualityTest>().SingleOrDefaultAsync(x => x.SampleId == sampleId && x.TestAgeDays == ageDays, ct);
        if (test is null) return ApplicationResult.NotFound(new { detail = "The scheduled test age was not found." });
        if (test.Version != request.ExpectedVersion)
            return ApplicationResult.Conflict(new { detail = "This test record changed. Refresh it before recording a result." });
        if (request.TestedAt < sample.CastAt)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["testedAt"] = ["A test cannot predate the cast time."] });

        var reason = request.Reason?.Trim() ?? "";
        if (test.StrengthMpa.HasValue && string.IsNullOrWhiteSpace(reason))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["Explain why an existing test result is being corrected."] });
        if (reason.Length > 500)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["Reason cannot exceed 500 characters."] });
        if (request.ReportDocumentId is { } docId && !await db.Set<M18Document>().AnyAsync(x =>
                x.DocumentId == docId && x.TripId == sample.TripId && x.IsCurrent &&
                x.ScanStatus == M18DocumentRules.ScanClean && x.StorageStatus == M18DocumentRules.StorageAvailable, ct))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["reportDocumentId"] = ["Use a current, clean-scanned M18 document belonging to this trip."] });

        var previous = new { test.StrengthMpa, test.Outcome, test.ReportDocumentId, test.TestedAt };
        test.StrengthMpa = request.StrengthMpa;
        test.TestedAt = request.TestedAt;
        test.ReportDocumentId = request.ReportDocumentId;
        test.RecordedByUserId = actorUserId;
        test.ResultReason = reason;
        test.Outcome = QualityPolicy.Evaluate(request.StrengthMpa, test.MinimumStrengthMpaSnapshot);
        test.Status = "Tested";
        test.Version++;
        sample.Version++;
        sample.UpdatedAt = DateTimeOffset.UtcNow;

        var allTests = await db.Set<M19QualityTest>().Where(x => x.SampleId == sampleId).ToListAsync(ct);
        sample.Status = QualityPolicy.RecomputeSampleStatus(allTests);
        AddEvent(tenantId, actorUserId, "Test", test.TestId, "TestResultRecorded",
            new { previous, test.StrengthMpa, test.Outcome, ageDays, reason });

        if (test.TestAgeDays >= 28 && test.Outcome == QualityPolicy.Fail)
            await OpenQualityDisputeAndHoldInvoicesAsync(sample, actorUserId, tenantId, ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The quality record changed concurrently. Refresh and retry." });
        }

        return ApplicationResult.Ok(new { test.TestId, test.TestAgeDays, test.DueAt, test.StrengthMpa, test.Outcome, sample.Status, test.Version });
    }

    public async Task<ApplicationResult> SaveCriteriaAsync(
        Guid tenantId, Guid actorUserId, M19SaveCriteriaRequest request, CancellationToken ct)
    {
        var type = QualityPolicy.NormalizeMaterialType(request.MaterialType);
        var grade = QualityPolicy.NormalizeGrade(request.Grade);
        var reference = request.StandardReference?.Trim() ?? "";
        var reason = request.ChangeReason?.Trim() ?? "";

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var overlap = await db.Set<M19QualityCriteria>().AnyAsync(x =>
            x.IsActive && x.MaterialType == type && x.Grade == grade && x.TestAgeDays == request.TestAgeDays &&
            (x.EffectiveUntil == null || x.EffectiveUntil >= request.EffectiveFrom) &&
            (request.EffectiveUntil == null || x.EffectiveFrom <= request.EffectiveUntil), ct);
        if (overlap)
            return ApplicationResult.Conflict(new { detail = "An active acceptance criterion already overlaps this effective period." });

        var row = new M19QualityCriteria
        {
            TenantId = tenantId, CriteriaId = Guid.NewGuid(), MaterialType = type, Grade = grade,
            TestAgeDays = request.TestAgeDays, MinimumStrengthMpa = request.MinimumStrengthMpa,
            StandardReference = reference, EffectiveFrom = request.EffectiveFrom,
            EffectiveUntil = request.EffectiveUntil, ChangeReason = reason,
            CreatedByUserId = actorUserId, CreatedAt = DateTimeOffset.UtcNow
        };
        db.Add(row);
        AddEvent(tenantId, actorUserId, "Criteria", row.CriteriaId, "AcceptanceCriteriaCreated",
            new { row.MaterialType, row.Grade, row.TestAgeDays, row.MinimumStrengthMpa, row.StandardReference, row.EffectiveFrom, row.EffectiveUntil, row.ChangeReason });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ApplicationResult.Created($"/api/v1/m19/criteria/{row.CriteriaId}",
            new { row.CriteriaId, row.MaterialType, row.Grade, row.TestAgeDays, row.MinimumStrengthMpa, row.StandardReference, row.EffectiveFrom, row.Version });
    }

    public async Task<ApplicationResult> CreateDisputeAsync(
        Guid tenantId, Guid actorUserId, M19CreateDisputeRequest request, CancellationToken ct)
    {
        var prior = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null)
            return ApplicationResult.Ok(new { prior.DisputeId, prior.Status, prior.Version });

        var type = request.Type?.Trim();
        var description = request.Description?.Trim() ?? "";
        if (type is not ("Quality" or "Quantity" or "Delay" or "Billing" or "Other") || description.Length is < 1 or > 2000)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["dispute"] = ["Choose a dispute type and provide a description up to 2,000 characters."]
            });
        if (request.SalesOrderId is null && request.TripId is null && request.ChallanId is null && request.InvoiceId is null && request.SampleId is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["source"] = ["Link the dispute to an order, trip, challan, invoice, or quality sample."]
            });

        var orderId = request.SalesOrderId;
        var tripId = request.TripId;
        var challanId = request.ChallanId;
        var branchId = Guid.Empty;
        Guid? plantId = null;
        var siteId = request.SiteId;
        var customerId = request.CustomerPartyId;

        if (request.SampleId is { } sampleId)
        {
            var sample = await db.Set<M19QualitySample>().SingleOrDefaultAsync(x => x.SampleId == sampleId, ct);
            if (sample is null) return ApplicationResult.NotFound();
            if (tripId.HasValue && tripId != sample.TripId || orderId.HasValue && orderId != sample.SalesOrderId)
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["source"] = ["Sample, order and trip references must match."] });
            tripId = sample.TripId; orderId = sample.SalesOrderId; siteId ??= sample.SiteId; branchId = sample.BranchId;
        }
        if (tripId is { } tid)
        {
            var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == tid, ct);
            if (trip is null) return ApplicationResult.NotFound();
            var pour = await db.Set<M08Pour>().SingleOrDefaultAsync(x => x.PourId == trip.PourId, ct);
            if (pour is null) return ApplicationResult.NotFound();
            if (orderId.HasValue && orderId != pour.SalesOrderId)
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["salesOrderId"] = ["Trip does not belong to the selected order."] });
            orderId = pour.SalesOrderId; branchId = trip.BranchId; plantId = trip.PlantId; siteId ??= pour.SiteId;
        }
        if (challanId is { } challanKey)
        {
            var challan = await db.Set<M09DeliveryChallan>().SingleOrDefaultAsync(x => x.ChallanId == challanKey, ct);
            if (challan is null) return ApplicationResult.NotFound();
            if (orderId.HasValue && orderId != challan.SalesOrderId || tripId.HasValue && tripId != challan.TripId)
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["challanId"] = ["Challan does not match the selected order or trip."] });
            orderId = challan.SalesOrderId; tripId = challan.TripId; branchId = challan.BranchId; siteId ??= challan.SiteId; customerId ??= challan.CustomerPartyId;
        }
        if (request.InvoiceId is { } invoiceId)
        {
            var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
            if (invoice is null) return ApplicationResult.NotFound();
            if (branchId != Guid.Empty && branchId != invoice.BranchId)
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["invoiceId"] = ["Invoice and delivery source belong to different branches."] });
            branchId = invoice.BranchId; siteId ??= invoice.SiteId; customerId ??= invoice.CustomerPartyId;
        }
        if (orderId is { } orderKey)
        {
            var order = await db.Set<M06SalesOrder>().SingleOrDefaultAsync(x => x.SalesOrderId == orderKey, ct);
            if (order is null) return ApplicationResult.NotFound();
            if (order.BranchId.HasValue && branchId != Guid.Empty && order.BranchId != branchId)
                return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["salesOrderId"] = ["Order does not belong to the selected branch."] });
            branchId = order.BranchId ?? branchId; siteId ??= order.SiteId; customerId ??= order.CustomerPartyId;
        }
        if (branchId == Guid.Empty)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["source"] = ["A branch-scoped source document is required."] });
        if (customerId.HasValue && !await db.Set<M03Party>().AnyAsync(x => x.PartyId == customerId, ct)) return ApplicationResult.NotFound();
        if (request.SupplierPartyId.HasValue && !await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.SupplierPartyId, ct)) return ApplicationResult.NotFound();

        var owner = request.OwnerUserId ?? actorUserId;
        if (!await db.Set<M02User>().AnyAsync(x => x.UserId == owner && x.Status == "Active", ct))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["ownerUserId"] = ["Choose an active tenant user."] });
        if (!await access.CanAccess("M19", actorUserId, "m19.disputes.create", branchId, plantId, owner, ct))
            return ApplicationResult.NotFound();

        var dispute = new M19Dispute
        {
            TenantId = tenantId, DisputeId = Guid.NewGuid(), IdempotencyKey = request.IdempotencyKey, BranchId = branchId,
            CustomerPartyId = customerId, SupplierPartyId = request.SupplierPartyId, SiteId = siteId, SalesOrderId = orderId,
            TripId = tripId, ChallanId = challanId, SampleId = request.SampleId, Type = type!, Description = description,
            OwnerUserId = owner, Status = "Open", OpenedAt = DateTimeOffset.UtcNow, OpenedByUserId = actorUserId, UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(dispute);
        if (request.InvoiceId is { } linkedInvoice)
            db.Add(new M19DisputeInvoice { TenantId = tenantId, DisputeId = dispute.DisputeId, InvoiceId = linkedInvoice });

        await AddInvoiceHoldsAsync(tenantId, actorUserId, dispute, ct);
        AddEvent(tenantId, actorUserId, "Dispute", dispute.DisputeId, "DisputeOpened",
            new { dispute.Type, dispute.Description, dispute.TripId, dispute.SalesOrderId, request.InvoiceId });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var existing = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
            if (existing is not null) return ApplicationResult.Ok(new { existing.DisputeId, existing.Status, existing.Version });
            return ApplicationResult.Conflict(new { detail = "Dispute creation conflicted with a concurrent request. Retry with the same request key." });
        }

        return ApplicationResult.Created($"/api/v1/m19/disputes/{dispute.DisputeId}",
            new { dispute.DisputeId, dispute.Status, dispute.Version });
    }

    public async Task<ApplicationResult> ChangeDisputeAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ChangeDisputeRequest request, CancellationToken ct)
    {
        var status = request.Status?.Trim();
        var permission = status == "Resolved" ? "m19.disputes.resolve" : "m19.disputes.update";
        var dispute = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.DisputeId == disputeId, ct);
        if (dispute is null || !await access.CanAccess("M19", actorUserId, permission, dispute.BranchId, null, dispute.OwnerUserId, ct))
            return ApplicationResult.NotFound();
        if (dispute.Version != request.ExpectedVersion)
            return ApplicationResult.Conflict(new { detail = "The dispute changed. Refresh before updating its status." });

        var reason = request.Reason?.Trim() ?? "";
        var resolution = request.Resolution?.Trim() ?? "";
        if (reason.Length is < 1 or > 500 || !QualityPolicy.CanTransitionDispute(dispute.Status, status))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["status"] = ["Choose a permitted next status and give a reason (maximum 500 characters)."]
            });
        if (request.CreditNoteId.HasValue || string.Equals(resolution, "CreditNote", StringComparison.OrdinalIgnoreCase))
            return ApplicationResult.Conflict(new { detail = "M11 credit-note persistence and authorized credit-note linking are not yet available; no credit-note resolution was recorded." });
        if (status == "Resolved" && resolution.Length is < 1 or > 500)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["resolution"] = ["Describe the verified resolution (maximum 500 characters)."]
            });

        var previous = dispute.Status;
        dispute.Status = status!;
        dispute.Resolution = resolution;
        dispute.UpdatedAt = DateTimeOffset.UtcNow;
        dispute.Version++;
        if (status is "Resolved" or "Rejected")
        {
            dispute.ResolvedAt = dispute.UpdatedAt;
            dispute.ResolvedByUserId = actorUserId;
        }

        AddEvent(tenantId, actorUserId, "Dispute", disputeId, "DisputeStatusChanged", new { previous, status, reason, resolution });
        if (status is "Resolved" or "Rejected")
            await ReleaseInvoiceHoldsWhenClearAsync(tenantId, actorUserId, disputeId, ct);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The dispute changed concurrently. Refresh and retry." });
        }

        return ApplicationResult.Ok(new { dispute.DisputeId, dispute.Status, dispute.Resolution, dispute.Version, dispute.ResolvedAt });
    }

    public async Task<ApplicationResult> AddDisputeEvidenceAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, Guid documentId, CancellationToken ct)
    {
        var dispute = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.DisputeId == disputeId, ct);
        if (dispute is null || !await access.CanAccess("M19", actorUserId, "m19.disputes.update", dispute.BranchId, null, dispute.OwnerUserId, ct))
            return ApplicationResult.NotFound();
        if (dispute.TripId is not { } tripId)
            return ApplicationResult.Conflict(new { detail = "Evidence links require a delivery-trip source." });

        var cleanDocument = await db.Set<M18Document>().AnyAsync(x =>
            x.DocumentId == documentId && x.TripId == tripId && x.IsCurrent &&
            x.ScanStatus == M18DocumentRules.ScanClean && x.StorageStatus == M18DocumentRules.StorageAvailable, ct);
        if (!cleanDocument)
            return ApplicationResult.NotFound(new { detail = "A current, malware-scanned M18 document for this trip was not found." });

        if (await db.Set<M19DisputeEvidence>().AnyAsync(x => x.DisputeId == disputeId && x.DocumentId == documentId, ct))
            return ApplicationResult.Ok(new { disputeId, documentId, alreadyLinked = true });

        db.Add(new M19DisputeEvidence
        {
            TenantId = tenantId, EvidenceId = Guid.NewGuid(), DisputeId = disputeId,
            DocumentId = documentId, AddedByUserId = actorUserId, AddedAt = DateTimeOffset.UtcNow
        });
        AddEvent(tenantId, actorUserId, "Dispute", disputeId, "EvidenceLinked", new { documentId });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { disputeId, documentId, linked = true });
    }

    public async Task<object> RefreshRemindersAsync(
        Guid tenantId, Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var samples = EfQualityReadStore.ScopeSamples(db, db.Set<M19QualitySample>().AsNoTracking(), scopes, actorUserId);
        var due = await (from test in db.Set<M19QualityTest>().AsNoTracking()
                         join sample in samples on new { test.TenantId, test.SampleId } equals new { sample.TenantId, sample.SampleId }
                         where test.Status == QualityPolicy.Scheduled && test.DueAt <= DateTimeOffset.UtcNow
                         select new { test.TestId, test.TestAgeDays, test.DueAt, sample.SampleId, sample.SampleNumber, sample.OwnerUserId })
            .Take(500).ToListAsync(ct);

        var created = 0;
        foreach (var item in due)
        {
            if (await db.Set<M02Notification>().AnyAsync(x => x.RecipientUserId == item.OwnerUserId && x.Kind == "M19TestDue" && x.EntityId == item.TestId, ct))
                continue;
            db.Add(new M02Notification
            {
                TenantId = tenantId, NotificationId = Guid.NewGuid(), RecipientUserId = item.OwnerUserId,
                Kind = "M19TestDue", EntityId = item.TestId,
                Payload = JsonSerializer.Serialize(new { item.SampleId, item.SampleNumber, item.TestAgeDays, item.DueAt }, Json),
                CreatedAt = DateTimeOffset.UtcNow
            });
            created++;
        }
        await db.SaveChangesAsync(ct);

        return new
        {
            dueTests = due.Count,
            notificationsCreated = created,
            providerDelivery = "In-app M02 notifications only; external channels are not configured here."
        };
    }

    private async Task OpenQualityDisputeAndHoldInvoicesAsync(M19QualitySample sample, Guid actor, Guid tenantId, CancellationToken ct)
    {
        if (await db.Set<M19Dispute>().AnyAsync(x => x.SampleId == sample.SampleId && x.Status != "Rejected", ct)) return;
        var order = await db.Set<M06SalesOrder>().SingleAsync(x => x.SalesOrderId == sample.SalesOrderId, ct);
        var dispute = new M19Dispute
        {
            TenantId = tenantId, DisputeId = Guid.NewGuid(), IdempotencyKey = Guid.NewGuid(), BranchId = sample.BranchId,
            CustomerPartyId = order.CustomerPartyId, SiteId = sample.SiteId, SalesOrderId = sample.SalesOrderId, TripId = sample.TripId,
            SampleId = sample.SampleId, Type = "Quality",
            Description = $"Failed {sample.MaterialType} test for sample {sample.SampleNumber}; manager review required.",
            OwnerUserId = sample.OwnerUserId, Status = "Open", OpenedAt = DateTimeOffset.UtcNow, OpenedByUserId = actor, UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(dispute);
        var managers = await (from user in db.Set<M02User>().AsNoTracking()
                              join assignment in db.Set<M02UserRole>().AsNoTracking() on new { user.TenantId, user.UserId } equals new { assignment.TenantId, assignment.UserId }
                              join grant in db.Set<M02RolePermission>().AsNoTracking() on new { assignment.TenantId, assignment.RoleId } equals new { grant.TenantId, grant.RoleId }
                              where user.Status == "Active" && grant.PermissionCode == "m19.disputes.resolve"
                              select user.UserId).Distinct().ToListAsync(ct);
        foreach (var managerId in managers)
        {
            if (await db.Set<M02Notification>().AnyAsync(x => x.RecipientUserId == managerId && x.Kind == "M19QualityDispute" && x.EntityId == dispute.DisputeId, ct))
                continue;
            db.Add(new M02Notification
            {
                TenantId = tenantId, NotificationId = Guid.NewGuid(), RecipientUserId = managerId,
                Kind = "M19QualityDispute", EntityId = dispute.DisputeId,
                Payload = JsonSerializer.Serialize(new { disputeId = dispute.DisputeId, sampleId = sample.SampleId, sample.SampleNumber }, Json),
                CreatedAt = DateTimeOffset.UtcNow
            });
        }
        await AddInvoiceHoldsAsync(tenantId, actor, dispute, ct);
        AddEvent(tenantId, actor, "Dispute", dispute.DisputeId, "FailedQualityTestDisputeOpened", new { sample.SampleId, sample.TripId });
    }

    private async Task AddInvoiceHoldsAsync(Guid tenantId, Guid actor, M19Dispute dispute, CancellationToken ct)
    {
        var ids = new List<Guid>();
        if (dispute.TripId is { } tripId)
        {
            var tripInvoices = await (from link in db.Set<M10InvoiceChallan>().AsNoTracking()
                                      join challan in db.Set<M09DeliveryChallan>().AsNoTracking() on new { link.TenantId, link.ChallanId } equals new { challan.TenantId, challan.ChallanId }
                                      join invoice in db.Set<M10Invoice>().AsNoTracking() on new { link.TenantId, link.InvoiceId } equals new { invoice.TenantId, invoice.InvoiceId }
                                      where challan.TripId == tripId && invoice.Status == "Posted"
                                      select invoice.InvoiceId).Distinct().ToListAsync(ct);
            ids.AddRange(tripInvoices);
        }
        if (dispute.SalesOrderId is { } orderId)
        {
            var orderInvoices = await (from line in db.Set<M10InvoiceLine>().AsNoTracking()
                                       join invoice in db.Set<M10Invoice>().AsNoTracking() on new { line.TenantId, line.InvoiceId } equals new { invoice.TenantId, invoice.InvoiceId }
                                       where line.SalesOrderId == orderId && invoice.Status == "Posted"
                                       select invoice.InvoiceId).Distinct().ToListAsync(ct);
            ids.AddRange(orderInvoices);
        }
        ids.AddRange(db.ChangeTracker.Entries<M19DisputeInvoice>().Where(x => x.State == EntityState.Added && x.Entity.DisputeId == dispute.DisputeId).Select(x => x.Entity.InvoiceId));
        foreach (var invoice in await db.Set<M10Invoice>().Where(x => ids.Distinct().Contains(x.InvoiceId) && x.Status == "Posted").ToListAsync(ct))
        {
            var alreadyLinked = db.ChangeTracker.Entries<M19DisputeInvoice>().Any(x => x.Entity.DisputeId == dispute.DisputeId && x.Entity.InvoiceId == invoice.InvoiceId) ||
                await db.Set<M19DisputeInvoice>().AnyAsync(x => x.DisputeId == dispute.DisputeId && x.InvoiceId == invoice.InvoiceId, ct);
            if (!alreadyLinked)
                db.Add(new M19DisputeInvoice { TenantId = tenantId, DisputeId = dispute.DisputeId, InvoiceId = invoice.InvoiceId });
            if (invoice.DisputeHold) continue;
            invoice.DisputeHold = true;
            db.Add(new M10InvoiceEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId, ActorUserId = actor,
                EventType = "DisputeHoldRaised", DetailJson = JsonSerializer.Serialize(new { disputeId = dispute.DisputeId }, Json), OccurredAt = DateTimeOffset.UtcNow
            });
        }
    }

    private async Task ReleaseInvoiceHoldsWhenClearAsync(Guid tenantId, Guid actor, Guid disputeId, CancellationToken ct)
    {
        var ids = await db.Set<M19DisputeInvoice>().Where(x => x.DisputeId == disputeId).Select(x => x.InvoiceId).ToListAsync(ct);
        foreach (var invoiceId in ids)
        {
            var another = await (from link in db.Set<M19DisputeInvoice>().AsNoTracking()
                                 join dispute in db.Set<M19Dispute>().AsNoTracking() on new { link.TenantId, link.DisputeId } equals new { dispute.TenantId, dispute.DisputeId }
                                 where link.InvoiceId == invoiceId && link.DisputeId != disputeId && (dispute.Status == "Open" || dispute.Status == "Investigating" || dispute.Status == "Escalated")
                                 select link.DisputeId).AnyAsync(ct);
            if (another) continue;
            var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId && x.Status == "Posted", ct);
            if (invoice is null || !invoice.DisputeHold) continue;
            invoice.DisputeHold = false;
            db.Add(new M10InvoiceEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), InvoiceId = invoiceId, ActorUserId = actor,
                EventType = "DisputeHoldReleased", DetailJson = JsonSerializer.Serialize(new { disputeId }, Json), OccurredAt = DateTimeOffset.UtcNow
            });
        }
    }

    private void AddEvent(Guid tenantId, Guid actor, string entityType, Guid entityId, string eventType, object detail) =>
        db.Add(new M19QualityEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), EntityType = entityType, EntityId = entityId,
            ActorUserId = actor, EventType = eventType, DetailJson = JsonSerializer.Serialize(detail, Json), OccurredAt = DateTimeOffset.UtcNow
        });

    // ── BR-M19-dispute-financial: Dispute resolution with Credit Note ────────
    public async Task<ApplicationResult> ResolveDisputeWithCreditAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ResolveWithCreditRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var dispute = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.DisputeId == disputeId, ct);
        if (dispute is null) return ApplicationResult.NotFound();
        if (dispute.Status is "Resolved" or "Rejected")
            return ApplicationResult.Conflict(new { detail = "Dispute is already resolved or closed." });
        if (request.Version != dispute.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict — please reload the dispute." });

        dispute.Status = "Resolved";
        dispute.CreditNoteId = request.CreditNoteId;
        dispute.SettledAmount = request.SettledAmount;
        dispute.ResolutionNotes = request.ResolutionNotes;
        dispute.Resolution = $"Resolved via Credit Note {request.CreditNoteId}";
        dispute.ResolvedAt = DateTimeOffset.UtcNow;
        dispute.ResolvedByUserId = actorUserId;
        dispute.UpdatedAt = DateTimeOffset.UtcNow;
        dispute.Version++;

        await ReleaseInvoiceHoldsWhenClearAsync(tenantId, actorUserId, disputeId, ct);
        AddEvent(tenantId, actorUserId, "Dispute", disputeId, "DisputeResolvedWithCredit", new { request.CreditNoteId, request.SettledAmount });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { dispute.DisputeId, dispute.Status, dispute.CreditNoteId, dispute.SettledAmount, dispute.Version });
    }

    // ── BR-M19-dispute-replacement: Dispute resolution with Replacement ──────
    public async Task<ApplicationResult> ResolveDisputeWithReplacementAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ResolveWithReplacementRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var dispute = await db.Set<M19Dispute>().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.DisputeId == disputeId, ct);
        if (dispute is null) return ApplicationResult.NotFound();
        if (dispute.Status is "Resolved" or "Rejected")
            return ApplicationResult.Conflict(new { detail = "Dispute is already resolved or closed." });
        if (request.Version != dispute.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict — please reload the dispute." });

        dispute.Status = "Resolved";
        dispute.ReplacementChallanId = request.ReplacementChallanId;
        dispute.ResolutionNotes = request.ResolutionNotes;
        dispute.Resolution = $"Resolved via Replacement Challan {request.ReplacementChallanId}";
        dispute.ResolvedAt = DateTimeOffset.UtcNow;
        dispute.ResolvedByUserId = actorUserId;
        dispute.UpdatedAt = DateTimeOffset.UtcNow;
        dispute.Version++;

        await ReleaseInvoiceHoldsWhenClearAsync(tenantId, actorUserId, disputeId, ct);
        AddEvent(tenantId, actorUserId, "Dispute", disputeId, "DisputeResolvedWithReplacement", new { request.ReplacementChallanId });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { dispute.DisputeId, dispute.Status, dispute.ReplacementChallanId, dispute.Version });
    }

    // ── BR-M19-lot: Lot / heat traceability update ───────────────────────────
    public async Task<ApplicationResult> UpdateSampleTracingAsync(
        Guid tenantId, Guid actorUserId, Guid sampleId, M19UpdateSampleTracingRequest request, CancellationToken ct)
    {
        var sample = await db.Set<M19QualitySample>().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SampleId == sampleId, ct);
        if (sample is null) return ApplicationResult.NotFound();
        if (request.Version != sample.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict — please reload the sample." });

        sample.LotNumber = request.LotNumber?.Trim();
        sample.HeatNumber = request.HeatNumber?.Trim();
        sample.BatchReference = request.BatchReference?.Trim();
        sample.MaterialGrade = request.MaterialGrade?.Trim();
        sample.MillCertificateReference = request.MillCertificateReference?.Trim();
        sample.UpdatedAt = DateTimeOffset.UtcNow;
        sample.Version++;

        AddEvent(tenantId, actorUserId, "Sample", sampleId, "TracingInformationUpdated", new
        {
            sample.LotNumber, sample.HeatNumber, sample.BatchReference, sample.MaterialGrade, sample.MillCertificateReference
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new
        {
            sample.SampleId, sample.LotNumber, sample.HeatNumber, sample.BatchReference,
            sample.MaterialGrade, sample.MillCertificateReference, sample.Version
        });
    }
}
