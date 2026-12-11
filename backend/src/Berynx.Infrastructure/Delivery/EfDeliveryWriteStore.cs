using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Delivery;
using Berynx.Application.DeliveryChallans;
using Berynx.Application.Documents;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;
using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Berynx.Infrastructure.Delivery;

public sealed partial class EfDeliveryWriteStore(
    BerynxDbContext db,
    ITenantModuleAccess access,
    IM08SecureEvidenceProvider evidenceProvider,
    IM18DocumentService documents,
    IChallanSyncService challans) : IDeliveryWriteStore, ISupplierTransportOptions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreatePourAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, M08PourWrite request, CancellationToken ct)
    {
        var schedule = await db.Set<M06DeliverySchedule>().SingleOrDefaultAsync(
            x => x.ScheduleId == request.ScheduleId, ct);
        if (schedule is null || schedule.Status != "Planned")
            return ApplicationResult.Conflict(new { detail = "Only an approved, planned M06 delivery schedule can become a pour." });
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var tenantTimeZone = TimeZoneInfo.FindSystemTimeZoneById(setup.TimeZone);
        var localWindowStart = TimeZoneInfo.ConvertTime(request.WindowStart, tenantTimeZone);
        if (DateOnly.FromDateTime(localWindowStart.DateTime) != schedule.DeliveryDate)
            throw new ValidationException("Pour window must fall on the delivery date approved in M06.");
        var existing = await db.Set<M08Pour>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ScheduleId == schedule.ScheduleId, ct);
        if (existing is not null)
        {
            if (!await access.CanAccess("M08", actorUserId, "m08.dispatch.view",
                    existing.BranchId, existing.PlantId, existing.CreatedByUserId, ct, write: false))
                return ApplicationResult.NotFound();
            return ApplicationResult.Ok(new { existing.PourId, existing.ScheduleId, existing.Status, duplicate = true });
        }
        var order = await db.Set<M06SalesOrder>()
            .SingleOrDefaultAsync(x => x.SalesOrderId == schedule.SalesOrderId, ct)
            ?? throw new ValidationException("The source M06 sales order was not found.");
        if (order.Status is not ("Confirmed" or "In fulfilment"))
            throw new ValidationException("The source sales order is not available for dispatch.");
        if (!await access.CanAccess("M06", actorUserId, "m06.orders.view",
                order.BranchId, null, order.SalesOwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        if (!await access.CanAccess("M08", actorUserId, "m08.pours.schedule",
                order.BranchId, request.PlantId ?? schedule.PreferredPlantId, actorUserId, ct))
            return ApplicationResult.NotFound();
        var line = await db.Set<M06SalesOrderLine>().AsNoTracking().SingleOrDefaultAsync(
            x => x.LineId == schedule.SalesOrderLineId &&
                 x.SalesOrderId == schedule.SalesOrderId, ct)
            ?? throw new ValidationException("The source delivery schedule line was not found.");
        if (line.ProductId != schedule.ProductId || order.BranchId is null)
            throw new ValidationException("The schedule product or branch no longer matches the sales order.");
        var customer = await db.Set<M03Party>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PartyId == order.CustomerPartyId, ct)
            ?? throw new ValidationException("The source M03 customer was not found.");
        if (customer.CreditStatus == "Blocked")
            return ApplicationResult.Conflict(new
            {
                detail = "Customer is blocked in M03; an authorized credit override and M02 approval are required.",
                creditState = "Blocked"
            });
        var product = await db.Set<M03Product>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ProductId == schedule.ProductId, ct)
            ?? throw new ValidationException("The scheduled M03 product was not found.");
        var site = schedule.SiteId is { } siteId
            ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x => x.SiteId == siteId, ct)
            : null;
        var plantId = request.PlantId ?? schedule.PreferredPlantId;
        M03Plant? plant = null;
        if (plantId is { } selectedPlant)
        {
            plant = await db.Set<M03Plant>().AsNoTracking().SingleOrDefaultAsync(
                x => x.PlantId == selectedPlant && x.IsActive, ct)
                ?? throw new ValidationException("Choose an active M03 plant.");
            if (plant.BranchId is { } plantBranch && order.BranchId != plantBranch)
                throw new ValidationException("The selected plant is outside the sales order branch.");
        }
        if (product.Category.Contains("RMC", StringComparison.OrdinalIgnoreCase) && plant is null)
            throw new ValidationException("RMC pours require an active plant assignment.");
        var overlappingCapacity = plant?.CapacityPerHour is not null
            ? await db.Set<M08Pour>().AsNoTracking()
                .Where(x => x.PlantId == plant.PlantId &&
                            x.WindowStart < request.WindowEnd && x.WindowEnd > request.WindowStart &&
                            (x.Status == "Scheduled" || x.Status == "In progress"))
                .SumAsync(x => (decimal?)x.ScheduledQuantity, ct) ?? 0m
            : 0m;
        var capacityWarning = plant?.CapacityPerHour is { } limit && overlappingCapacity + schedule.Quantity > limit;
        var pour = new M08Pour
        {
            TenantId = tenantId, PourId = Guid.NewGuid(), ScheduleId = schedule.ScheduleId,
            SalesOrderId = order.SalesOrderId, SalesOrderLineId = line.LineId, ProductId = product.ProductId,
            SiteId = schedule.SiteId, BranchId = order.BranchId.Value, PlantId = plant?.PlantId,
            ProductNameSnapshot = product.Name, CustomerNameSnapshot = order.CustomerNameSnapshot,
            SiteNameSnapshot = site?.Name ?? "", ProductCategorySnapshot = product.Category,
            WindowStart = request.WindowStart, WindowEnd = request.WindowEnd,
            ScheduledQuantity = schedule.Quantity, Slump = request.Slump?.Trim() ?? "",
            PlacementMethod = request.PlacementMethod, PumpType = request.PumpType?.Trim() ?? "",
            PumpQuantity = request.PumpQuantity, CustomerEngineer = request.CustomerEngineer?.Trim() ?? "",
            Coordinator = request.Coordinator?.Trim() ?? "",
            SpecialInstructions = request.SpecialInstructions?.Trim() ?? "",
            CreatedByUserId = actorUserId, CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(pour);
        db.Add(new M02AuditEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(),
            ActorUserId = actorUserId, ActorSubject = actorSubject,
            Action = "M08 pour scheduled", EntityType = "M08Pour", EntityId = pour.PourId,
            Before = "{}", After = JsonSerializer.Serialize(new
            {
                pour.ScheduleId, pour.SalesOrderId, pour.ScheduledQuantity, pour.PlantId,
                capacityWarning, overlappingCapacity
            }, Json), At = DateTimeOffset.UtcNow
        });
        schedule.Status = "Released";
        if (order.Status == "Confirmed")
        {
            M06Rules.RequireTransition(order.Status, "In fulfilment");
            order.Status = "In fulfilment";
        }
        order.Version++;
        order.UpdatedAt = DateTimeOffset.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The schedule or sales order changed concurrently. Reload and retry." });
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "A pour has already been created from this M06 schedule." });
        }
        return ApplicationResult.Created($"/api/v1/m08/pours/{pour.PourId}", new
        {
            pour.PourId, pour.ScheduleId, pour.Status, pour.Version, capacityWarning,
            capacityPerHour = plant?.CapacityPerHour,
            creditState = customer.CreditStatus,
            creditFactsState = "Outstanding and overdue transactions are unavailable; M03 master status only.",
            notificationState = "External notification provider unavailable."
        });
    }

    public async Task<ApplicationResult> PlanTripsAsync(
        Guid actorUserId, Guid tenantId, Guid pourId, M08TripPlanWrite request, CancellationToken ct)
    {
        await using var transaction = request.Trips.Any(x => x.SupplierTransport != null)
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var pour = await db.Set<M08Pour>().SingleOrDefaultAsync(x => x.PourId == pourId, ct);
        if (pour is null || !await access.CanAccess("M08", actorUserId, "m08.trips.plan",
                pour.BranchId, pour.PlantId, pour.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (pour.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The pour changed. Reload and retry.", pour.Version });
        if (pour.Status is not ("Scheduled" or "In progress"))
            return ApplicationResult.Conflict(new { detail = "Trips can only be planned for a scheduled or in-progress pour." });
        var existingTrips = await db.Set<M08Trip>().Where(x => x.PourId == pourId).ToListAsync(ct);
        if (existingTrips.Any(x => x.Status is not ("Cancelled" or "Breakdown")))
            return ApplicationResult.Conflict(new { detail = "Trips already exist; use a reviewed trip amendment instead of replacing them." });
        if (request.Trips.Sum(x => x.PlannedQuantity) > pour.ScheduledQuantity)
            throw new ValidationException("Trip planned quantities exceed the pour quantity.");
        var now = DateTimeOffset.UtcNow;
        var newTrips = new List<M08Trip>();
        foreach (var input in request.Trips)
        {
            var supplierTransport = input.SupplierTransport;
            var carrierReference = supplierTransport?.CarrierReference?.Trim();
            if (supplierTransport is not null)
            {
                if (input.VehicleId != null || input.DriverId != null || carrierReference is not { Length: > 0 and <= 100 } ||
                    carrierReference.Any(char.IsControl))
                    throw new ValidationException("Choose a supplier carrier reference or a registered vehicle and driver.");
                if (!await MayPlanSupplierTransport(actorUserId, pour, ct)) return ApplicationResult.Forbid();
                var line = await SupplierCommitments(pour).SingleOrDefaultAsync(x => x.PurchaseOrderLineId == supplierTransport.PurchaseOrderLineId, ct);
                if (line is null || !await MayReadCommitment(actorUserId, pour, line.OrderOwnerId, ct))
                    return ApplicationResult.Conflict(new { detail = "Choose an acknowledged supplier commitment for this plant, branch, site and sales-order line." });
                var planInRequest = newTrips.Where(x => x.SupplierPurchaseOrderLineId == supplierTransport.PurchaseOrderLineId).Sum(x => x.PlannedQuantity);
                if (input.PlannedQuantity + planInRequest > line.AvailableQuantity)
                    return ApplicationResult.Conflict(new { detail = "The planned load exceeds the remaining supplier commitment." });
            }
            var vehicle = input.VehicleId is { } vehicleId
                ? await db.Set<M03Vehicle>().AsNoTracking().SingleOrDefaultAsync(
                    x => x.VehicleId == vehicleId && x.IsActive, ct)
                  ?? throw new ValidationException("Choose an active M03 vehicle.")
                : null;
            var driver = input.DriverId is { } driverId
                ? await db.Set<M03Driver>().AsNoTracking().SingleOrDefaultAsync(
                    x => x.DriverId == driverId && x.IsActive, ct)
                  ?? throw new ValidationException("Choose an active M03 driver.")
                : null;
            if (supplierTransport is null && pour.ProductCategorySnapshot.Contains("RMC", StringComparison.OrdinalIgnoreCase) &&
                (vehicle is null || driver is null))
                throw new ValidationException("RMC trips require both a transit mixer and driver.");
            if (vehicle is not null && vehicle.Capacity < input.PlannedQuantity)
                throw new ValidationException($"Trip load {input.PlannedQuantity} exceeds vehicle capacity {vehicle.Capacity}.");
            if (driver is not null && driver.LicenceExpiresOn < DateOnly.FromDateTime(pour.WindowStart.UtcDateTime))
                throw new ValidationException($"Driver licence for {driver.Name} expires before the pour.");
            if (vehicle is not null && new[]
                {
                    vehicle.InsuranceExpiresOn, vehicle.PucExpiresOn, vehicle.FitnessExpiresOn
                }.Any(expiry => expiry is { } date && date < DateOnly.FromDateTime(pour.WindowStart.UtcDateTime)))
                throw new ValidationException($"Vehicle {vehicle.RegistrationNumber} has expired compliance documents.");
            if (vehicle is not null)
                await EnsureNoAssignmentConflict(pour, vehicle.VehicleId, null, ct);
            if (driver is not null)
                await EnsureNoAssignmentConflict(pour, null, driver.DriverId, ct);
            if (newTrips.Any(x =>
                    vehicle is not null && x.VehicleId == vehicle.VehicleId ||
                    driver is not null && x.DriverId == driver.DriverId))
                throw new ValidationException("A vehicle or driver cannot be assigned to two trips in the same pour window.");
            var trip = new M08Trip
            {
                TenantId = tenantId, TripId = Guid.NewGuid(), PourId = pourId,
                BranchId = pour.BranchId, PlantId = pour.PlantId,
                VehicleId = vehicle?.VehicleId, DriverId = driver?.DriverId,
                SupplierPurchaseOrderLineId = supplierTransport?.PurchaseOrderLineId, SupplierCarrierReference = carrierReference,
                Number = $"{pourId:N}"[..12].ToUpperInvariant() + $"-{existingTrips.Count + newTrips.Count + 1:D2}",
                Status = "Planned", PlannedQuantity = input.PlannedQuantity,
                LotOrHeatNumber = input.LotOrHeatNumber?.Trim() ?? "",
                MtcReference = input.MtcReference?.Trim() ?? "",
                IdempotencyKey = Guid.NewGuid().ToString("N"),
                CreatedByUserId = actorUserId, CreatedAt = now
            };
            newTrips.Add(trip);
        }
        pour.Version++;
        pour.UpdatedAt = now;
        db.AddRange(newTrips);
        try
        {
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The pour or supplier commitment changed. Reload and retry." });
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.SerializationFailure)
        {
            return ApplicationResult.Conflict(new { detail = "The supplier commitment changed. Reload and retry." });
        }
        catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
        {
            return ApplicationResult.Conflict(new { detail = "The supplier commitment changed. Reload and retry." });
        }
        return ApplicationResult.Created($"/api/v1/m08/pours/{pourId}",
            new { pour.PourId, pour.Status, pour.Version, trips = newTrips.Select(x => new { x.TripId, x.Number, x.PlannedQuantity, x.SupplierCarrierReference }) });
    }

    public async Task<ApplicationResult> RecordTripActionAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08TripActionWrite request, CancellationToken ct)
    {
        if (request.Action == "Completed")
            await access.RequireModule("M09", write: true, cancellationToken: ct);
        var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await access.CanAccess("M08", actorUserId, "m08.trips.update",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (trip.SupplierPurchaseOrderLineId != null && !await access.CanAccess("M08", actorUserId, "m08.trips.supplier_transport",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return ApplicationResult.Forbid();
        var previousAction = await db.Set<M08DriverAction>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ActionId == request.ActionId, ct);
        if (previousAction is not null)
        {
            if (previousAction.TripId != tripId || previousAction.DriverId != trip.DriverId || previousAction.ActionType != request.Action)
                return ApplicationResult.Conflict(new { detail = "Action ID was already used for another trip." });
            return ApplicationResult.Ok(new
            {
                previousAction.ActionId, previousAction.State, previousAction.RejectionReason,
                duplicate = true, trip.Status, trip.Version
            });
        }
        if (trip.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Trip changed. Reload its timeline and retry.", trip.Version });
        if (trip.DriverId is null && trip.SupplierPurchaseOrderLineId is null)
            return ApplicationResult.Conflict(new { detail = "Assign a driver before recording driver workflow actions." });
        var fromStatus = trip.Status;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var next = request.Action switch
        {
            "Loaded" => "Loading",
            "Dispatched" => "Dispatched",
            "At site" => "At site",
            "Unloading" => "Unloading",
            "Completed" => "Completed",
            "Rejected" => "Rejected",
            "Returned" => "Returned",
            "Breakdown" => "Breakdown",
            "Cancelled" => "Cancelled",
            _ => throw new ValidationException("Unknown trip action.")
        };
        M08Rules.RequireTripTransition(trip.Status, next);
        M08Rules.ValidateTimestampSequence(trip, request.Action, request.DeviceAt);
        if (request.Action == "Loaded")
        {
            if (request.LoadedQuantity is not { } load || load <= 0 || load > trip.PlannedQuantity ||
                string.IsNullOrWhiteSpace(request.BatchSlipNumber))
                throw new ValidationException("Loading requires a positive quantity within plan and a batch-slip number.");
            if (trip.SupplierPurchaseOrderLineId is { } supplierLine)
            {
                var supplierPour = await db.Set<M08Pour>().AsNoTracking().SingleAsync(x => x.PourId == trip.PourId, ct);
                var commitment = await SupplierCommitments(supplierPour).SingleOrDefaultAsync(x => x.PurchaseOrderLineId == supplierLine, ct);
                if (commitment is null || !await MayReadCommitment(actorUserId, supplierPour, commitment.OrderOwnerId, ct) ||
                    load > commitment.AvailableQuantity + trip.PlannedQuantity)
                    return ApplicationResult.Conflict(new { detail = "The supplier commitment no longer covers this planned load." });
            }
            trip.LoadedQuantity = load;
            trip.BatchSlipNumber = request.BatchSlipNumber.Trim();
            trip.LoadedAt = request.DeviceAt;
        }
        if (request.Action == "Dispatched")
        {
            trip.DispatchedAt = request.DeviceAt;
            if (trip.SupplierPurchaseOrderLineId is { } supplierLineId)
            {
                var supplierLine = await db.Set<M07PurchaseOrderLine>().AsNoTracking()
                    .SingleAsync(x => x.PurchaseOrderLineId == supplierLineId, ct);
                trip.PurchaseCostSnapshot = PurchaseCostEvidence.ValueFor(supplierLine.Rate, trip.LoadedQuantity);
                trip.PurchaseRateSnapshot = trip.PurchaseCostSnapshot.HasValue ? supplierLine.Rate : null;
                trip.CostSnapshotJson = JsonSerializer.Serialize(new
                {
                    basis = "Supplier purchase commitment", state = trip.PurchaseCostSnapshot.HasValue ? "Estimated" : "Unknown",
                    supplierLine.PurchaseOrderId, supplierLine.PurchaseOrderLineId, supplierLine.SourceSalesOrderLineId,
                    quantity = trip.LoadedQuantity, unit = supplierLine.UnitCode, amount = trip.PurchaseCostSnapshot, capturedAt = DateTimeOffset.UtcNow
                }, Json);
            }
            else
            {
                var source = await db.Set<M08Pour>().AsNoTracking().Where(x => x.PourId == trip.PourId)
                    .Join(db.Set<M06SalesOrder>(), x => new { x.TenantId, x.SalesOrderId },
                        x => new { x.TenantId, x.SalesOrderId },
                        (pour, order) => new { pour.SalesOrderLineId, order.ConfirmedPurchaseCostsJson })
                    .SingleAsync(ct);
                var costs = source.ConfirmedPurchaseCostsJson is { } snapshot
                    ? JsonSerializer.Deserialize<ConfirmedPurchaseCosts>(snapshot, PurchaseCostEvidence.Json) : null;
                var estimate = costs?.Lines.SingleOrDefault(x => x.OrderLineId == source.SalesOrderLineId)?.Source;
                if (estimate is not null && trip.LoadedQuantity > 0)
                {
                    trip.PurchaseCostSnapshot = PurchaseCostEvidence.ValueFor(estimate.Rate, trip.LoadedQuantity);
                    trip.PurchaseRateSnapshot = trip.PurchaseCostSnapshot.HasValue ? estimate.Rate : null;
                }
                trip.CostSnapshotJson = JsonSerializer.Serialize(new
                {
                    basis = "Dispatch material estimate",
                    state = trip.PurchaseCostSnapshot.HasValue ? "Estimated" : "Unknown",
                    source.SalesOrderLineId, source = estimate, quantity = trip.LoadedQuantity,
                    unit = estimate?.Unit, amount = trip.PurchaseCostSnapshot, capturedAt = DateTimeOffset.UtcNow
                }, Json);
            }
        }
        if (request.Action == "At site") trip.ArrivedAt = request.DeviceAt;
        if (request.Action == "Unloading") trip.UnloadingStartedAt = request.DeviceAt;
        if (request.Action is "Rejected" or "Returned" or "Breakdown" or "Cancelled")
        {
            if (string.IsNullOrWhiteSpace(request.ExceptionReason))
                throw new ValidationException("An exception reason is required.");
            trip.ExceptionType = request.ExceptionType?.Trim() ?? request.Action;
            trip.ExceptionReason = request.ExceptionReason.Trim();
        }
        if (request.Action == "Completed")
        {
            if (string.IsNullOrWhiteSpace(request.ReceiverName))
                throw new ValidationException("Receiver name is required to complete a delivery.");
            var delivered = request.DeliveredQuantity ?? 0m;
            var returned = request.ReturnedQuantity ?? 0m;
            if (delivered < 0 || returned < 0 || delivered + returned > trip.LoadedQuantity)
                throw new ValidationException("Delivered and returned quantities cannot exceed the loaded quantity.");
            if (delivered + returned == 0m)
                throw new ValidationException("Completed trips must record delivered or returned quantity.");
            if (returned > 0 && string.IsNullOrWhiteSpace(request.ExceptionReason))
                throw new ValidationException("Returned quantity requires an exception reason.");
            if (returned > 0)
            {
                trip.ExceptionType = string.IsNullOrWhiteSpace(request.ExceptionType) ? "Returned" : request.ExceptionType.Trim();
                trip.ExceptionReason = request.ExceptionReason!.Trim();
            }
            var pour = await db.Set<M08Pour>().SingleAsync(x => x.PourId == trip.PourId, ct);
            var orderLine = await db.Set<M06SalesOrderLine>()
                .SingleAsync(x => x.LineId == pour.SalesOrderLineId, ct);
            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var tolerance = pour.ProductCategorySnapshot.Contains("RMC", StringComparison.OrdinalIgnoreCase)
                ? setup.M06RmcOverdeliveryTolerancePercent
                : pour.ProductCategorySnapshot.Contains("steel", StringComparison.OrdinalIgnoreCase)
                    ? setup.M06SteelOverdeliveryTolerancePercent : 0m;
            M08Rules.ValidateDeliveredQuantity(orderLine.OrderedQuantity,
                orderLine.DeliveredQuantity, delivered, tolerance);
            trip.DeliveredQuantity = delivered;
            trip.ReturnedQuantity = returned;
            trip.CompletedAt = request.DeviceAt;
            trip.ReceiverName = request.ReceiverName?.Trim();
            trip.ReceiverMobile = request.ReceiverMobile?.Trim();
            if (!string.IsNullOrWhiteSpace(request.SignatureReference) &&
                !string.Equals(request.SignatureReference.Trim(), trip.SignatureReference, StringComparison.OrdinalIgnoreCase) ||
                !string.IsNullOrWhiteSpace(request.PhotoReference) &&
                !string.Equals(request.PhotoReference.Trim(), trip.PhotoReference, StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Evidence references must come from a completed M18 upload for this trip.");
            var evidenceReady = false;
            if (M08Rules.HasSubmittedEvidenceReference(trip) &&
                M08SecureEvidenceReviewRules.TryParseAssetIds(trip.SignatureReference, trip.PhotoReference, out var evidenceIds))
            {
                var scanned = await evidenceProvider.GetForReviewAsync(trip.TenantId, trip.TripId, evidenceIds, ct);
                evidenceReady = M08SecureEvidenceReviewRules.IsReviewable(
                    trip.TenantId, trip.TripId, trip.SignatureReference, trip.PhotoReference, scanned);
                if (!evidenceReady)
                    throw new ValidationException("Uploaded delivery evidence must finish a clean malware scan before it can be submitted for supervisor review.");
            }
            trip.EvidenceState = evidenceReady ? "Submitted" : "Missing";
            orderLine.DeliveredQuantity += delivered;
            pour.DeliveredQuantity += delivered;
            pour.ReturnedQuantity += returned;
            if (pour.Status == "Scheduled")
            {
                M08Rules.RequirePourTransition(pour.Status, "In progress");
                pour.Status = "In progress";
            }
            if (pour.DeliveredQuantity >= pour.ScheduledQuantity)
            {
                M08Rules.RequirePourTransition(pour.Status, "Completed");
                pour.Status = "Completed";
            }
            pour.Version++;
        }
        else if (request.Action == "Loaded")
        {
            var pour = await db.Set<M08Pour>().SingleAsync(x => x.PourId == trip.PourId, ct);
            if (pour.Status == "Scheduled")
            {
                M08Rules.RequirePourTransition(pour.Status, "In progress");
                pour.Status = "In progress";
                pour.Version++;
            }
        }
        trip.Status = next;
        trip.Version++;
        var receivedAt = DateTimeOffset.UtcNow;
        var action = new M08DriverAction
        {
            TenantId = tenantId, DriverActionId = Guid.NewGuid(), TripId = tripId,
            DriverId = trip.DriverId, ActionId = request.ActionId,
            ActionType = request.Action, State = "Sent", DeviceAt = request.DeviceAt, ReceivedAt = receivedAt
        };
        db.Add(action);
        db.Add(TripEvent(tenantId, tripId, actorUserId, request.Action,
            fromStatus, next, new
            {
                request.LoadedQuantity, request.DeliveredQuantity, request.ReturnedQuantity,
                request.ReceiverName, request.SignatureReference, request.PhotoReference, trip.EvidenceState, trip.ExceptionType, trip.ExceptionReason
            }, request.DeviceAt, request.ActionId));
        if (request.Action == "Completed")
        {
            var pour = await db.Set<M08Pour>().SingleAsync(x => x.PourId == trip.PourId, ct);
            var order = await db.Set<M06SalesOrder>().SingleAsync(x => x.SalesOrderId == pour.SalesOrderId, ct);
            var line = await db.Set<M06SalesOrderLine>().SingleAsync(x => x.LineId == pour.SalesOrderLineId, ct);
            await challans.CreateFromCompletedTripAsync(tenantId, actorUserId, trip, pour, order, line, ct);
        }
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "Trip or order quantities changed concurrently; reload and retry." });
        }
        return ApplicationResult.Ok(new
        {
            trip.TripId, trip.Number, trip.Status, trip.Version, actionId = action.ActionId,
            actionState = action.State, trip.EvidenceState,
            billingEligibility = trip.EvidenceState == "Verified" ? "Eligible for M09 challan evaluation" : "Unverified; not invoice-eligible"
        });
    }

    public async Task<ApplicationResult> ReviewEvidenceAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08EvidenceReviewWrite request, CancellationToken ct)
    {
        var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await access.CanAccess("M08", actorUserId, "m08.evidence.review",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (trip.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Trip changed. Reload the evidence review.", trip.Version });
        if (!M08Rules.CanReviewReceiverEvidence(trip))
            return ApplicationResult.Conflict(new { detail = "Only submitted evidence for a completed, unreviewed trip can be decided." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (request.Decision == "Verify")
        {
            if (!M08SecureEvidenceReviewRules.TryParseAssetIds(
                    trip.SignatureReference, trip.PhotoReference, out var assetIds))
                throw new ValidationException("Evidence must reference secure M18 document asset IDs.");
            var evidence = await evidenceProvider.GetForReviewAsync(tenantId, trip.TripId, assetIds, ct);
            if (!evidence.IsAvailable)
                return ApplicationResult.ServiceUnavailable(
                    "Secure evidence review is unavailable",
                    evidence.Detail ?? "Configure M18 secure storage and malware scanning before verification.");
            if (!M08SecureEvidenceReviewRules.IsReviewable(tenantId, trip.TripId,
                    trip.SignatureReference, trip.PhotoReference, evidence))
                return ApplicationResult.Conflict(new { detail = "Evidence is missing, cross-tenant, not cleanly scanned, unavailable, or lacks a current, clean-scanned M18 evidence." });
            await access.RequireModule("M09", write: true, cancellationToken: ct);
        }

        var now = DateTimeOffset.UtcNow;
        var oldEvidenceState = trip.EvidenceState;
        trip.EvidenceState = request.Decision == "Verify" ? "Verified" : "Rejected";
        trip.ReceiverVerifiedAt = request.Decision == "Verify" ? now : null;
        trip.ReceiverVerifiedByUserId = request.Decision == "Verify" ? actorUserId : null;
        trip.EvidenceDecisionReason = request.Reason;
        trip.Version++;
        var actionId = "evidence-review-" + Guid.NewGuid().ToString("N");
        db.Add(TripEvent(tenantId, tripId, actorUserId,
            request.Decision == "Verify" ? "Receiver evidence verified" : "Receiver evidence rejected",
            trip.Status, trip.Status,
            new
            {
                decision = request.Decision, reason = request.Reason, version = trip.Version,
                verifiedBy = trip.ReceiverVerifiedByUserId, verifiedAt = trip.ReceiverVerifiedAt,
                oldEvidenceState, trip.SignatureReference, trip.PhotoReference
            }, now, actionId));
        if (!await challans.SyncReceiverVerificationAsync(tenantId, actorUserId, trip,
                request.Decision == "Verify" ? "Receiver evidence verified" : "Receiver evidence rejected", ct))
            return ApplicationResult.Conflict(new { detail = "The linked challan is missing or already invoiced; evidence cannot be re-reviewed." });
        if (M08SecureEvidenceReviewRules.TryParseAssetIds(trip.SignatureReference, trip.PhotoReference, out var reviewedAssetIds))
            await documents.RecordReviewAsync(trip.TripId, actorUserId, trip.EvidenceState, request.Reason, reviewedAssetIds, ct);
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "Evidence was reviewed concurrently. Reload and decide once." });
        }
        return ApplicationResult.Ok(new
        {
            trip.TripId, trip.EvidenceState, trip.ReceiverVerifiedByUserId,
            trip.ReceiverVerifiedAt, trip.EvidenceDecisionReason, trip.Version,
            challanEligibility = request.Decision == "Verify" ? "Delivered" : "Unverified"
        });
    }

    public async Task<ApplicationResult> ResubmitEvidenceAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08EvidenceResubmissionWrite request, CancellationToken ct)
    {
        var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await access.CanAccess("M08", actorUserId, "m08.trips.update",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (trip.Status != "Completed" || trip.EvidenceState is not ("Rejected" or "Missing"))
            return ApplicationResult.Conflict(new { detail = "Evidence can only be resubmitted for a completed trip whose evidence is missing or rejected." });
        if (trip.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Trip changed. Reload before resubmitting evidence.", trip.Version });
        if (!string.IsNullOrWhiteSpace(request.SignatureReference) &&
            !string.Equals(request.SignatureReference.Trim(), trip.SignatureReference, StringComparison.OrdinalIgnoreCase) ||
            !string.IsNullOrWhiteSpace(request.PhotoReference) &&
            !string.Equals(request.PhotoReference.Trim(), trip.PhotoReference, StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Evidence references must come from a completed M18 upload for this trip.");
        if (!M08SecureEvidenceReviewRules.TryParseAssetIds(trip.SignatureReference, trip.PhotoReference, out var resubmittedIds))
            throw new ValidationException("Upload at least one signature or photo and wait for the clean scan before resubmitting.");
        var resubmittedEvidence = await evidenceProvider.GetForReviewAsync(trip.TenantId, trip.TripId, resubmittedIds, ct);
        if (!M08SecureEvidenceReviewRules.IsReviewable(trip.TenantId, trip.TripId,
                trip.SignatureReference, trip.PhotoReference, resubmittedEvidence))
            return ApplicationResult.Conflict(new { detail = "Evidence must be current, trip-bound, and clean-scanned before resubmission." });
        var oldSignature = trip.SignatureReference;
        var oldPhoto = trip.PhotoReference;
        var fromState = trip.EvidenceState;
        trip.ReceiverName = request.ReceiverName.Trim();
        trip.ReceiverMobile = request.ReceiverMobile?.Trim();
        trip.EvidenceState = "Submitted";
        trip.ReceiverVerifiedAt = null;
        trip.ReceiverVerifiedByUserId = null;
        trip.EvidenceDecisionReason = null;
        trip.Version++;
        var now = DateTimeOffset.UtcNow;
        db.Add(TripEvent(tenantId, tripId, actorUserId, "Receiver evidence resubmitted",
            trip.Status, trip.Status,
            new { fromState, reason = request.Reason.Trim(), oldSignature, oldPhoto,
                trip.SignatureReference, trip.PhotoReference, trip.ReceiverName }, now,
            "evidence-resubmit-" + Guid.NewGuid().ToString("N")));
        if (!await challans.SyncReceiverVerificationAsync(tenantId, actorUserId, trip, "Receiver evidence resubmitted", ct))
            return ApplicationResult.Conflict(new { detail = "The linked challan is missing or already invoiced." });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "Trip changed concurrently. Reload and retry." });
        }
        return ApplicationResult.Ok(new { trip.TripId, trip.EvidenceState, trip.Version });
    }

    public async Task<DeliveryUploadOutcome> UploadTripEvidenceAsync(
        Guid actorUserId, Guid tripId, string purpose, string? fileName,
        string? contentType, long? contentLength, Stream body, CancellationToken ct)
    {
        var trip = await db.Set<M08Trip>().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await access.CanAccess("M08", actorUserId, "m08.trips.update",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return new DeliveryUploadOutcome(404);
        if (contentLength is > 10 * 1024 * 1024)
            return new DeliveryUploadOutcome(413, ProblemTitle: "Evidence file is too large",
                ProblemDetail: "The maximum evidence file size is 10 MB.");
        try
        {
            var result = await documents.UploadTripEvidenceAsync(trip, actorUserId, purpose, fileName, contentType, body, ct);
            if (result.ScanStatus == M18DocumentRules.ScanRejected)
                return new DeliveryUploadOutcome(422, ProblemTitle: "Evidence rejected by malware scan", ProblemDetail: result.Detail);
            return result.ScanStatus == M18DocumentRules.ScanPending
                ? new DeliveryUploadOutcome(503, Payload: result)
                : new DeliveryUploadOutcome(200, Payload: result);
        }
        catch (M18UploadRejectedException ex)
        {
            return new DeliveryUploadOutcome(ex.StatusCode, ProblemTitle: "Evidence upload rejected", ProblemDetail: ex.Message);
        }
        catch (ArgumentException ex)
        {
            return new DeliveryUploadOutcome(400, ValidationErrors: new Dictionary<string, string[]> { ["evidence"] = [ex.Message] });
        }
    }

    public async Task<DeliveryUploadOutcome> RetryEvidenceScanAsync(
        Guid actorUserId, Guid tripId, Guid documentId, CancellationToken ct)
    {
        var trip = await db.Set<M08Trip>().AsNoTracking().SingleOrDefaultAsync(x => x.TripId == tripId, ct);
        if (trip is null || !await access.CanAccess("M08", actorUserId, "m08.trips.update",
                trip.BranchId, trip.PlantId, trip.CreatedByUserId, ct))
            return new DeliveryUploadOutcome(404);
        try
        {
            var result = await documents.RetryScanAsync(tripId, documentId, actorUserId, ct);
            if (result.ScanStatus == M18DocumentRules.ScanRejected)
                return new DeliveryUploadOutcome(422, ProblemTitle: "Evidence rejected by malware scan", ProblemDetail: result.Detail);
            return result.ScanStatus == M18DocumentRules.ScanPending
                ? new DeliveryUploadOutcome(503, Payload: result)
                : new DeliveryUploadOutcome(200, Payload: result);
        }
        catch (M18UploadRejectedException ex)
        {
            return new DeliveryUploadOutcome(ex.StatusCode, ProblemTitle: "Evidence scan retry rejected", ProblemDetail: ex.Message);
        }
    }

    private async Task EnsureNoAssignmentConflict(M08Pour target, Guid? vehicleId, Guid? driverId, CancellationToken ct)
    {
        var assignments = await (
            from trip in db.Set<M08Trip>().AsNoTracking()
            join pour in db.Set<M08Pour>().AsNoTracking()
                on new { trip.TenantId, trip.PourId } equals new { pour.TenantId, pour.PourId }
            where trip.Status != "Completed" && trip.Status != "Cancelled" &&
                  trip.Status != "Rejected" && trip.Status != "Returned" &&
                  (vehicleId != null && trip.VehicleId == vehicleId ||
                   driverId != null && trip.DriverId == driverId) &&
                  pour.WindowStart < target.WindowEnd && pour.WindowEnd > target.WindowStart
            select new { pour.WindowStart, pour.WindowEnd }
        ).ToListAsync(ct);
        M08Rules.ValidateAssignment(target.WindowStart, target.WindowEnd,
            assignments.Select(x => (x.WindowStart, x.WindowEnd)));
    }

    private static M08TripEvent TripEvent(
        Guid tenantId, Guid tripId, Guid actorId, string eventType, string from,
        string to, object detail, DateTimeOffset deviceAt, string actionId) =>
        new()
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), TripId = tripId,
            ActorUserId = actorId, EventType = eventType, FromStatus = from,
            ToStatus = to, DetailJson = JsonSerializer.Serialize(detail, Json),
            DeviceAt = deviceAt, ReceivedAt = DateTimeOffset.UtcNow, ActionId = actionId
        };
}
