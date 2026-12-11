using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.DeliveryChallans;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.DeliveryChallans;

public sealed class EfChallanSyncService(BerynxDbContext db) : IChallanSyncService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task CreateFromCompletedTripAsync(
        Guid tenantId, Guid actorUserId, M08Trip trip, M08Pour pour,
        M06SalesOrder order, M06SalesOrderLine line, CancellationToken ct)
    {
        if (trip.Status != "Completed")
            throw new ValidationException("Only a completed M08 trip can generate a challan.");
        var existing = await db.Set<M09DeliveryChallan>()
            .SingleOrDefaultAsync(x => x.TripId == trip.TripId, ct);
        if (existing is not null) return;
        if (order.BranchId is not { } branchId)
            throw new ValidationException("A branch is required to number a delivery challan.");
        var tenantRow = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenantRow);
        var series = setup.Series.SingleOrDefault(x =>
            x.BranchId == branchId && x.Document.Equals("Challan", StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException("Configure a Challan numbering series for this branch before completing delivery.");
        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(setup.TimeZone);
        var localDeliveredAt = TimeZoneInfo.ConvertTime(trip.CompletedAt!.Value, timeZone);
        var challanDate = DateOnly.FromDateTime(localDeliveredAt.DateTime);
        var startMonth = setup.StartMonth ?? 4;
        var financialYear = challanDate.Year - (challanDate.Month < startMonth ? 1 : 0);
        var sequences = await db.Database.SqlQuery<long>($"""
            INSERT INTO m09_challan_number_counter
                ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
            VALUES ({tenantId}, {branchId}, {"Challan"}, {financialYear}, 2)
            ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
            DO UPDATE SET "NextNumber" = m09_challan_number_counter."NextNumber" + 1
            RETURNING "NextNumber" - 1 AS "Value"
            """).ToListAsync(ct);
        var sequence = sequences.Single();
        var vehicle = trip.VehicleId is { } vehicleId
            ? await db.Set<M03Vehicle>().AsNoTracking().SingleOrDefaultAsync(x => x.VehicleId == vehicleId, ct)
            : null;
        var driver = trip.DriverId is { } driverId
            ? await db.Set<M03Driver>().AsNoTracking().SingleOrDefaultAsync(x => x.DriverId == driverId, ct)
            : null;
        var plant = pour.PlantId is { } plantId
            ? await db.Set<M03Plant>().AsNoTracking().SingleOrDefaultAsync(x => x.PlantId == plantId, ct)
            : null;
        var grossValue = line.OrderedQuantity > 0
            ? decimal.Round(trip.DeliveredQuantity * line.Total / line.OrderedQuantity, 2, MidpointRounding.AwayFromZero)
            : 0m;
        var challan = new M09DeliveryChallan
        {
            TenantId = tenantId,
            ChallanId = Guid.NewGuid(),
            TripId = trip.TripId,
            PourId = pour.PourId,
            SalesOrderId = order.SalesOrderId,
            SalesOrderLineId = line.LineId,
            BranchId = branchId,
            CustomerPartyId = order.CustomerPartyId,
            SiteId = order.SiteId,
            ProductId = line.ProductId,
            Number = SetupRules.Number(series, startMonth, challanDate, sequence),
            ChallanDate = challanDate,
            DeliveredAt = trip.CompletedAt.Value,
            Status = M09Rules.StatusForReceiverVerification(M08Rules.IsReceiverVerified(trip)),
            CustomerNameSnapshot = order.CustomerNameSnapshot,
            SiteAddressSnapshot = order.SiteAddressSnapshot,
            OrderNumberSnapshot = order.Number,
            CustomerPoNumberSnapshot = order.CustomerPoNumber,
            ProductNameSnapshot = line.ProductNameSnapshot,
            UnitCodeSnapshot = line.UnitCode,
            DeliveredQuantity = trip.DeliveredQuantity,
            ReturnedQuantity = trip.ReturnedQuantity,
            UnitRateSnapshot = line.Rate,
            TaxPercentSnapshot = line.GstPercent,
            DeliveredValueSnapshot = grossValue,
            VehicleNumberSnapshot = vehicle?.RegistrationNumber ?? "",
            DriverNameSnapshot = driver?.Name ?? "",
            PlantNameSnapshot = plant?.Name ?? "",
            BatchSlipNumber = trip.BatchSlipNumber ?? "",
            ReceiverName = trip.ReceiverName,
            ReceiverMobile = trip.ReceiverMobile,
            EvidenceState = trip.EvidenceState,
            ReceiverVerifiedAt = trip.ReceiverVerifiedAt,
            SignatureReference = trip.SignatureReference,
            PhotoReference = trip.PhotoReference,
            CreatedAt = DateTimeOffset.UtcNow,
            CreatedByUserId = actorUserId
        };
        db.Add(challan);
        db.Add(new M09ChallanEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ChallanId = challan.ChallanId,
            ActorUserId = actorUserId,
            EventType = "Generated from completed trip",
            DetailJson = JsonSerializer.Serialize(new
            {
                tripId = trip.TripId, tripNumber = trip.Number, deliveredQuantity = trip.DeliveredQuantity,
                trip.EvidenceState, challan.Status, challan.Number
            }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
    }

    public async Task<bool> SyncReceiverVerificationAsync(
        Guid tenantId, Guid actorUserId, M08Trip trip, string eventType, CancellationToken ct)
    {
        var challan = await db.Set<M09DeliveryChallan>()
            .SingleOrDefaultAsync(x => x.TripId == trip.TripId, ct);
        if (challan is null || challan.InvoiceId is not null) return false;

        var nextStatus = M09Rules.StatusForReceiverVerification(M08Rules.IsReceiverVerified(trip));
        if (challan.Status != nextStatus) M09Rules.RequireTransition(challan.Status, nextStatus);
        challan.Status = nextStatus;
        challan.EvidenceState = trip.EvidenceState;
        challan.ReceiverName = trip.ReceiverName;
        challan.ReceiverMobile = trip.ReceiverMobile;
        challan.SignatureReference = trip.SignatureReference;
        challan.PhotoReference = trip.PhotoReference;
        challan.ReceiverVerifiedAt = trip.ReceiverVerifiedAt;
        challan.Version++;
        db.Add(new M09ChallanEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), ChallanId = challan.ChallanId,
            ActorUserId = actorUserId,
            EventType = eventType,
            DetailJson = JsonSerializer.Serialize(new
            {
                tripId = trip.TripId, trip.EvidenceState, trip.ReceiverVerifiedByUserId,
                trip.ReceiverVerifiedAt, trip.EvidenceDecisionReason
            }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        return true;
    }
}
