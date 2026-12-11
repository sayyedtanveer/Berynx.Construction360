using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Masters;
using Berynx.Domain.Delivery;
using Berynx.Application.Masters.Queries;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    private sealed record ImportUndoItem(string EntityType, Guid Id, bool Created, long ExpectedVersion, string? BeforeJson, string? BusinessKey = null);
    internal sealed record ImportSourceRow(int Number, Dictionary<string, string> Fields);
    private sealed record ImportBatchData(Dictionary<string, string>[] Rows, ImportUndoItem[] Undo);
    private sealed record ImportPartyUndo(M03Party Party, string[] Roles);

    public async Task<ApplicationResult> CreateVehicle(M02User user, VehicleWrite request, CancellationToken ct)
    {
        await ValidateNewVehicle(request, ct);
        var registration = MasterNormalizationPolicy.NormalizeRegistration(request.RegistrationNumber);
        if (await VehicleRegistrationExists(registration, ct))
            throw new ValidationException("A vehicle with this registration number already exists.");
        var row = AddVehicle(user, request, registration, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/vehicles/{row.VehicleId}", row);
    }

    private async Task ValidateNewVehicle(VehicleWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.RegistrationNumber) || request.RegistrationNumber.Length > 20 ||
            request.Capacity <= 0 || string.IsNullOrWhiteSpace(request.Type) ||
            string.IsNullOrWhiteSpace(request.CapacityUnitCode) ||
            request.Ownership is not ("Own" or "Hired"))
            throw new ValidationException("Enter a registration number, type, positive capacity and Own/Hired status.");
        if (request.Ownership == "Hired" && (request.TransporterPartyId is null ||
            !await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == request.TransporterPartyId && x.RoleCode == "Transporter", ct)))
            throw new ValidationException("Hired vehicles must be linked to a transporter party.");
        if (!await db.Set<M03Unit>().AnyAsync(x =>
                x.UnitCode == request.CapacityUnitCode.Trim().ToUpperInvariant() && x.IsActive, ct))
            throw new ValidationException("Select an active capacity unit.");
    }

    private M03Vehicle AddVehicle(M02User user, VehicleWrite request, string registration, string action)
    {
        var row = new M03Vehicle
        {
            TenantId = user.TenantId,
            VehicleId = Guid.NewGuid(),
            RegistrationNumber = registration,
            Type = request.Type.Trim(),
            Capacity = request.Capacity,
            CapacityUnitCode = request.CapacityUnitCode.Trim().ToUpperInvariant(),
            Ownership = request.Ownership,
            TransporterPartyId = request.TransporterPartyId,
            InsuranceExpiresOn = request.InsuranceExpiresOn,
            PucExpiresOn = request.PucExpiresOn,
            FitnessExpiresOn = request.FitnessExpiresOn,
            Version = 1
        };
        db.Add(row);
        masters.Audit(user, action, "M03Vehicle", row.VehicleId, null, row);
        return row;
    }

    public async Task<object> UpdateVehicle(M02User user, Guid vehicleId, VehicleWrite request, CancellationToken ct)
    {
        var row = await db.Set<M03Vehicle>().SingleOrDefaultAsync(x => x.VehicleId == vehicleId, ct)
            ?? throw new KeyNotFoundException("Vehicle was not found.");
        if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (string.IsNullOrWhiteSpace(request.RegistrationNumber) || request.RegistrationNumber.Length > 20 ||
            request.Capacity <= 0 || string.IsNullOrWhiteSpace(request.Type) ||
            request.Ownership is not ("Own" or "Hired"))
            throw new ValidationException("Enter a registration number, type, positive capacity and Own/Hired status.");
        var registration = MasterNormalizationPolicy.NormalizeRegistration(request.RegistrationNumber);
        if (await db.Set<M03Vehicle>().AnyAsync(x => x.VehicleId != vehicleId &&
                x.RegistrationNumber == registration, ct))
            throw new ValidationException("A vehicle with this registration number already exists.");
        if (request.Ownership == "Hired" && (request.TransporterPartyId is null ||
            !await db.Set<M03PartyRole>().AnyAsync(x =>
                x.PartyId == request.TransporterPartyId && x.RoleCode == "Transporter", ct)))
            throw new ValidationException("Hired vehicles must be linked to a transporter party.");
        if (!await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == request.CapacityUnitCode && x.IsActive, ct))
            throw new ValidationException("Select an active capacity unit.");
        var before = new { row.RegistrationNumber, row.Type, row.Capacity, row.Ownership };
        row.RegistrationNumber = registration;
        row.Type = request.Type.Trim();
        row.Capacity = request.Capacity;
        row.CapacityUnitCode = request.CapacityUnitCode.Trim().ToUpperInvariant();
        row.Ownership = request.Ownership;
        row.TransporterPartyId = request.TransporterPartyId;
        row.InsuranceExpiresOn = request.InsuranceExpiresOn;
        row.PucExpiresOn = request.PucExpiresOn;
        row.FitnessExpiresOn = request.FitnessExpiresOn;
        row.Version++;
        masters.Audit(user, "Update", "M03Vehicle", vehicleId, before, row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeactivateVehicle(M02User user, Guid vehicleId, long version, CancellationToken ct)
    {
        await StageVehicleDeactivation(user, vehicleId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageVehicleDeactivation(M02User user, Guid vehicleId, long version, string action, CancellationToken ct)
    {
        var row = await db.Set<M03Vehicle>().SingleOrDefaultAsync(x => x.VehicleId == vehicleId, ct)
            ?? throw new KeyNotFoundException("Vehicle was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03Vehicle", vehicleId, new { isActive = true }, new { isActive = false });
    }

    public async Task<ApplicationResult> CreateDriver(M02User user, DriverWrite request, CancellationToken ct)
    {
        var mobile = await ValidateNewDriver(request, ct);
        var row = AddDriver(user, request, mobile, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/drivers/{row.DriverId}", row);
    }

    private async Task<string> ValidateNewDriver(DriverWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.LicenceNumber))
            throw new ValidationException("Driver name and licence number are required.");
        var mobile = MasterNormalizationPolicy.NormalizeMobile(request.Mobile)
            ?? throw new ValidationException("Driver mobile is required.");
        if (request.VehicleId is { } vehicleId &&
            !await db.Set<M03Vehicle>().AnyAsync(x => x.VehicleId == vehicleId && x.IsActive, ct))
            throw new ValidationException("Select an active vehicle.");
        return mobile;
    }

    private M03Driver AddDriver(M02User user, DriverWrite request, string mobile, string action)
    {
        var row = new M03Driver
        {
            TenantId = user.TenantId,
            DriverId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Mobile = mobile,
            LicenceNumber = request.LicenceNumber.Trim().ToUpperInvariant(),
            LicenceExpiresOn = request.LicenceExpiresOn,
            VehicleId = request.VehicleId
        };
        db.Add(row);
        masters.Audit(user, action, "M03Driver", row.DriverId, null, row);
        return row;
    }

    public async Task<object> UpdateDriver(M02User user, Guid driverId, DriverWrite request, CancellationToken ct)
    {
        var row = await db.Set<M03Driver>().SingleOrDefaultAsync(x => x.DriverId == driverId, ct)
            ?? throw new KeyNotFoundException("Driver was not found.");
        if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.LicenceNumber))
            throw new ValidationException("Driver name and licence number are required.");
        var mobile = MasterNormalizationPolicy.NormalizeMobile(request.Mobile)
            ?? throw new ValidationException("Driver mobile is required.");
        var licence = request.LicenceNumber.Trim().ToUpperInvariant();
        if (await db.Set<M03Driver>().AnyAsync(x => x.DriverId != driverId && x.LicenceNumber == licence, ct))
            throw new ValidationException("A driver with this licence number already exists.");
        if (request.VehicleId is { } vehicleId &&
            !await db.Set<M03Vehicle>().AnyAsync(x => x.VehicleId == vehicleId && x.IsActive, ct))
            throw new ValidationException("Select an active vehicle.");
        var before = new { row.Name, row.Mobile, row.LicenceNumber, row.VehicleId, row.LicenceExpiresOn };
        row.Name = request.Name.Trim();
        row.Mobile = mobile;
        row.LicenceNumber = licence;
        row.LicenceExpiresOn = request.LicenceExpiresOn;
        row.VehicleId = request.VehicleId;
        row.Version++;
        masters.Audit(user, "Update", "M03Driver", driverId, before, row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeactivateDriver(M02User user, Guid driverId, long version, CancellationToken ct)
    {
        await StageDriverDeactivation(user, driverId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageDriverDeactivation(M02User user, Guid driverId, long version, string action, CancellationToken ct)
    {
        var row = await db.Set<M03Driver>().SingleOrDefaultAsync(x => x.DriverId == driverId, ct)
            ?? throw new KeyNotFoundException("Driver was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03Driver", driverId, new { isActive = true }, new { isActive = false });
    }

    public async Task<ApplicationResult> CreateEquipment(M02User user, EquipmentWrite request, CancellationToken ct)
    {
        await ValidateEquipment(request, ct);
        var row = AddEquipment(user, request, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/equipment/{row.EquipmentId}", row);
    }

    private async Task ValidateEquipment(EquipmentWrite request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.EquipmentType) ||
            string.IsNullOrWhiteSpace(request.PumpType) || request.Capacity is < 0)
            throw new ValidationException("Enter the equipment name, equipment type and pump type. Capacity cannot be negative.");
        if (request.Name.Trim().Length > 160 || request.EquipmentType.Trim().Length > 48 ||
            request.PumpType.Trim().Length > 32)
            throw new ValidationException("Use at most 160 characters for the name, 48 for equipment type, and 32 for pump type.");
        if (request.Capacity is { } capacity &&
            (capacity >= 1_000_000_000_000_000m || decimal.Round(capacity, 3) != capacity))
            throw new ValidationException("Capacity must fit 15 whole and three decimal digits.");
        if (request.CapacityUnitCode is { } capacityUnit &&
            !await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == capacityUnit && x.IsActive, ct))
            throw new ValidationException("Select an active capacity unit.");
        if (request.OwnerPartyId is { } ownerId &&
            !await db.Set<M03Party>().AnyAsync(x => x.PartyId == ownerId && x.IsActive, ct))
            throw new ValidationException("Equipment owner party was not found.");
    }

    private M03Equipment AddEquipment(M02User user, EquipmentWrite request, string action)
    {
        var row = new M03Equipment
        {
            TenantId = user.TenantId,
            EquipmentId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            EquipmentType = request.EquipmentType.Trim(),
            PumpType = request.PumpType.Trim(),
            Capacity = request.Capacity,
            CapacityUnitCode = MasterNormalizationPolicy.Clean(request.CapacityUnitCode),
            OwnerPartyId = request.OwnerPartyId,
            InsuranceExpiresOn = request.InsuranceExpiresOn,
            FitnessExpiresOn = request.FitnessExpiresOn
        };
        db.Add(row);
        masters.Audit(user, action, "M03Equipment", row.EquipmentId, null, row);
        return row;
    }

    public async Task<object> UpdateEquipment(
        M02User user, Guid equipmentId, EquipmentWrite request, CancellationToken ct)
    {
        var row = await db.Set<M03Equipment>().SingleOrDefaultAsync(x => x.EquipmentId == equipmentId, ct)
            ?? throw new KeyNotFoundException("Equipment was not found.");
        if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.EquipmentType) ||
            request.Capacity is < 0)
            throw new ValidationException("Equipment name, type and a non-negative capacity are required.");
        if (request.OwnerPartyId is { } ownerId &&
            !await db.Set<M03Party>().AnyAsync(x => x.PartyId == ownerId && x.IsActive, ct))
            throw new ValidationException("Equipment owner party was not found.");
        if (request.CapacityUnitCode is { } unitCode &&
            !await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == unitCode && x.IsActive, ct))
            throw new ValidationException("Select an active capacity unit.");
        var before = new { row.Name, row.EquipmentType, row.PumpType, row.Capacity, row.OwnerPartyId };
        row.Name = request.Name.Trim();
        row.EquipmentType = request.EquipmentType.Trim();
        row.PumpType = request.PumpType.Trim();
        row.Capacity = request.Capacity;
        row.CapacityUnitCode = MasterNormalizationPolicy.Clean(request.CapacityUnitCode);
        row.OwnerPartyId = request.OwnerPartyId;
        row.InsuranceExpiresOn = request.InsuranceExpiresOn;
        row.FitnessExpiresOn = request.FitnessExpiresOn;
        row.Version++;
        masters.Audit(user, "Update", "M03Equipment", equipmentId, before, row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeactivateEquipment(M02User user, Guid equipmentId, long version, CancellationToken ct)
    {
        await StageEquipmentDeactivation(user, equipmentId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageEquipmentDeactivation(M02User user, Guid equipmentId, long version, string action, CancellationToken ct)
    {
        var row = await db.Set<M03Equipment>().SingleOrDefaultAsync(x => x.EquipmentId == equipmentId, ct)
            ?? throw new KeyNotFoundException("Equipment was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03Equipment", equipmentId, new { isActive = true }, new { isActive = false });
    }

    public async Task<object> RefreshFleetExpiryNotifications(M02User user, int? days, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var horizon = days is 7 or 15 or 30 ? days.Value : 30;
        var alerts = await EfMastersReadStore.ComputeFleetExpiryAlerts(db, today, horizon, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, ct);
        var keys = alerts.Select(alert => $"M03FleetExpiry:{alert.Document}:{alert.ExpiresOn:yyyyMMdd}")
            .Distinct().ToArray();
        var entityIds = alerts.Select(x => x.Id).Distinct().ToArray();
        var existing = await db.Set<M02Notification>().AsNoTracking()
            .Where(x => keys.Contains(x.Kind) && x.EntityId.HasValue && entityIds.Contains(x.EntityId.Value))
            .Select(x => new { x.Kind, x.EntityId, x.RecipientUserId })
            .ToListAsync(ct);
        var recipients = await db.Set<M02User>().Where(x => x.Status == "Active").ToListAsync(ct);
        var visibleRecipients = new List<Guid>();
        foreach (var recipient in recipients)
            if (await masters.HasTenantWidePermission(recipient.UserId, "masters.view", ct))
                visibleRecipients.Add(recipient.UserId);

        var created = 0;
        foreach (var alert in alerts)
        {
            var kind = $"M03FleetExpiry:{alert.Document}:{alert.ExpiresOn:yyyyMMdd}";
            foreach (var recipientId in visibleRecipients)
            {
                if (existing.Any(x => x.Kind == kind && x.EntityId == alert.Id && x.RecipientUserId == recipientId))
                    continue;
                var notificationId = Guid.NewGuid();
                db.Add(new M02Notification
                {
                    TenantId = user.TenantId,
                    NotificationId = notificationId,
                    RecipientUserId = recipientId,
                    Kind = kind,
                    EntityId = alert.Id,
                    Payload = JsonSerializer.Serialize(new
                    {
                        alert.Type, alert.Name, alert.Document, alert.ExpiresOn,
                        alert.DaysRemaining, alert.Urgency
                    }),
                    CreatedAt = DateTimeOffset.UtcNow
                });
                masters.Audit(user, "FleetExpiryNotificationCreated", "M02Notification", notificationId,
                    null, new { recipientId, alert.Type, alert.Id, alert.Document, alert.ExpiresOn });
                created++;
            }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new
        {
            created,
            alerts = alerts.Length,
            recipients = visibleRecipients.Count,
            externalDeliveryVerified = false,
            deliveryStatus = "Internal M02 notifications were created; external provider delivery is not configured or verified."
        };
    }

    public async Task<ApplicationResult> RequestFleetOverride(
        M02User user, Guid vehicleId, CreditOverrideWrite request, CancellationToken ct)
    {
        var row = await db.Set<M03Vehicle>().SingleOrDefaultAsync(x => x.VehicleId == vehicleId, ct)
            ?? throw new KeyNotFoundException("Vehicle was not found.");
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500)
            throw new ValidationException("A reason is required for an expired-document dispatch override.");
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            vehicleId, row.RegistrationNumber, row.InsuranceExpiresOn, row.PucExpiresOn,
            row.FitnessExpiresOn, request.Reason
        });
        var requestId = await approvals.Submit(new ApprovalSubmission(
            "M03FleetExpiryOverride", vehicleId, null, null, user.UserId, 0, null, null,
            "ExpiredDocument", snapshot), ct);
        return requestId is null
            ? ApplicationResult.Conflict(new { detail = "No active M02 fleet-expiry approval rule is configured; dispatch remains blocked." })
            : ApplicationResult.Accepted($"/api/v1/m02/approvals/{requestId}", new { approvalRequestId = requestId });
    }

    public async Task<ApplicationResult> CreateUnit(M02User user, UnitWrite request, CancellationToken ct)
    {
        var code = ValidateUnit(request);
        if (await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == code, ct))
            throw new ValidationException("A unit with this code already exists.");
        var row = AddUnit(user, request, code, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/units/{row.UnitCode}", row);
    }

    private static string ValidateUnit(UnitWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Symbol) ||
            request.Name.Length > 80 || request.Symbol.Length > 16)
            throw new ValidationException("Unit name and symbol are required.");
        return MasterNormalizationPolicy.NormalizeUnitCode(request.UnitCode);
    }

    private M03Unit AddUnit(M02User user, UnitWrite request, string code, string auditAction)
    {
        var row = new M03Unit
        {
            TenantId = user.TenantId,
            UnitCode = code,
            Name = request.Name.Trim(),
            Symbol = request.Symbol.Trim(),
            Version = 1
        };
        db.Add(row);
        masters.Audit(user, auditAction, "M03Unit", Guid.Empty, null, row);
        return row;
    }

    public async Task<object> UpdateUnit(M02User user, string unitCode, UnitWrite request, CancellationToken ct)
    {
        var code = MasterNormalizationPolicy.NormalizeUnitCode(unitCode);
        var row = await db.Set<M03Unit>().SingleOrDefaultAsync(x => x.UnitCode == code, ct)
            ?? throw new KeyNotFoundException("Unit was not found.");
        if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (MasterNormalizationPolicy.NormalizeUnitCode(request.UnitCode) != code ||
            string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 80 ||
            string.IsNullOrWhiteSpace(request.Symbol) || request.Symbol.Length > 16)
            throw new ValidationException("Unit code is immutable; provide a valid name and symbol.");
        var before = new { row.Name, row.Symbol };
        row.Name = request.Name.Trim();
        row.Symbol = request.Symbol.Trim();
        row.Version++;
        masters.Audit(user, "Update", "M03Unit", Guid.Empty, before,
            new { row.UnitCode, row.Name, row.Symbol, row.Version });
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeactivateUnit(M02User user, string unitCode, long version, CancellationToken ct)
    {
        await StageUnitDeactivation(user, unitCode, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageUnitDeactivation(M02User user, string unitCode, long version, string action, CancellationToken ct)
    {
        var code = MasterNormalizationPolicy.NormalizeUnitCode(unitCode);
        var row = await db.Set<M03Unit>().SingleOrDefaultAsync(x => x.UnitCode == code, ct)
            ?? throw new KeyNotFoundException("Unit was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        if (await db.Set<M03Product>().AnyAsync(x => x.BaseUnitCode == code, ct) ||
            await db.Set<M03UnitConversion>().AnyAsync(x => x.FromUnitCode == code || x.ToUnitCode == code, ct))
            throw new ValidationException("A unit referenced by products or conversions cannot be deactivated.");
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03Unit", Guid.Empty, new { row.UnitCode, isActive = true },
            new { row.UnitCode, isActive = false });
    }

    public async Task<ApplicationResult> CreateConversion(M02User user, ConversionWrite request, CancellationToken ct)
    {
        var (from, to, factor) = await ValidateConversion(request, ct);
        var existing = await db.Set<M03UnitConversion>().SingleOrDefaultAsync(x =>
            x.FromUnitCode == from && x.ToUnitCode == to, ct);
        if (existing is not null)
        {
            if (existing.Version != request.Version) throw new DbUpdateConcurrencyException();
            var before = new { existing.ToUnitsPerFromUnit, existing.IsActive };
            existing.ToUnitsPerFromUnit = factor;
            existing.IsActive = true;
            existing.Version++;
            masters.Audit(user, "Update", "M03UnitConversion", existing.ConversionId, before, existing);
            await db.SaveChangesAsync(ct);
            return ApplicationResult.Ok(new
            {
                existing.ConversionId, existing.FromUnitCode, existing.ToUnitCode,
                existing.ToUnitsPerFromUnit,
                reverseFactor = decimal.Round(1m / existing.ToUnitsPerFromUnit, 9, MidpointRounding.AwayFromZero),
                existing.Version
            });
        }
        var row = AddConversion(user, from, to, factor, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/unit-conversions/{row.ConversionId}", new
        {
            row.ConversionId, row.FromUnitCode, row.ToUnitCode, row.ToUnitsPerFromUnit,
            reverseFactor = decimal.Round(1m / row.ToUnitsPerFromUnit, 9, MidpointRounding.AwayFromZero)
        });
    }

    private async Task<(string From, string To, decimal Factor)> ValidateConversion(ConversionWrite request, CancellationToken ct)
    {
        var from = MasterNormalizationPolicy.NormalizeUnitCode(request.FromUnitCode);
        var to = MasterNormalizationPolicy.NormalizeUnitCode(request.ToUnitCode);
        if (from == to || request.Factor <= 0)
            throw new ValidationException("Choose two different units and a positive conversion factor.");
        if (!await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == from && x.IsActive, ct) ||
            !await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == to && x.IsActive, ct))
            throw new ValidationException("Both units must be active.");
        var factor = request.Factor;
        if (string.CompareOrdinal(from, to) > 0)
        {
            (from, to) = (to, from);
            if (factor <= 0.000000001m)
                throw new ValidationException("The reciprocal conversion factor exceeds the supported range.");
            factor = decimal.Round(1m / factor, 9, MidpointRounding.AwayFromZero);
        }
        if (factor <= 0 || factor >= 1_000_000_000m || decimal.Round(factor, 9) != factor)
            throw new ValidationException("The normalized conversion factor must fit nine whole and nine decimal digits.");
        return (from, to, factor);
    }

    private M03UnitConversion AddConversion(M02User user, string from, string to, decimal factor, string action)
    {
        var row = new M03UnitConversion
        {
            TenantId = user.TenantId,
            ConversionId = Guid.NewGuid(),
            FromUnitCode = from,
            ToUnitCode = to,
            ToUnitsPerFromUnit = factor
        };
        db.Add(row);
        masters.Audit(user, action, "M03UnitConversion", row.ConversionId, null, row);
        return row;
    }

    public async Task DeactivateConversion(M02User user, Guid conversionId, long version, CancellationToken ct)
    {
        await StageConversionDeactivation(user, conversionId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageConversionDeactivation(M02User user, Guid conversionId, long version, string action, CancellationToken ct)
    {
        var row = await db.Set<M03UnitConversion>().SingleOrDefaultAsync(x => x.ConversionId == conversionId, ct)
            ?? throw new KeyNotFoundException("Unit conversion was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03UnitConversion", conversionId,
            new { isActive = true }, new { row.IsActive, row.Version });
    }

    public async Task<object> CreatePaymentTerm(M02User user, PaymentTermWrite request, CancellationToken ct)
    {
        ValidatePaymentTerm(request);
        var row = await db.Set<M03PaymentTerm>().SingleOrDefaultAsync(x => x.Name == request.Name.Trim(), ct);
        if (row is not null)
        {
            if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
            var before = new { row.DueDays, row.LedgerCode, row.IsActive };
            row.DueDays = request.DueDays;
            row.LedgerCode = MasterNormalizationPolicy.Clean(request.LedgerCode);
            row.IsActive = true;
            row.Version++;
            masters.Audit(user, "Update", "M03PaymentTerm", row.PaymentTermId, before, row);
        }
        else
        {
            row = AddPaymentTerm(user, request, "Create");
        }
        await db.SaveChangesAsync(ct);
        return row;
    }

    private static void ValidatePaymentTerm(PaymentTermWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 100 || request.DueDays is < 0 or > 3650)
            throw new ValidationException("Enter a payment-term name and due days from 0 to 3650.");
    }

    private M03PaymentTerm AddPaymentTerm(M02User user, PaymentTermWrite request, string auditAction)
    {
        var row = new M03PaymentTerm
        {
            TenantId = user.TenantId,
            PaymentTermId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            DueDays = request.DueDays,
            LedgerCode = MasterNormalizationPolicy.Clean(request.LedgerCode)
        };
        db.Add(row);
        masters.Audit(user, auditAction, "M03PaymentTerm", row.PaymentTermId, null, row);
        return row;
    }

    public async Task DeactivatePaymentTerm(M02User user, Guid paymentTermId, long version, CancellationToken ct)
    {
        var row = await db.Set<M03PaymentTerm>().SingleOrDefaultAsync(x => x.PaymentTermId == paymentTermId, ct)
            ?? throw new KeyNotFoundException("Payment term was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, "Deactivate", "M03PaymentTerm", paymentTermId,
            new { isActive = true }, new { isActive = false });
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> CreateChargeType(M02User user, ChargeTypeWrite request, CancellationToken ct)
    {
        ValidateChargeType(request);
        var code = request.Code.Trim().ToUpperInvariant();
        var row = await db.Set<M03ChargeType>().SingleOrDefaultAsync(x => x.Code == code, ct);
        if (row is not null)
        {
            if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
            var before = new { row.Name, row.LedgerCode, row.HsnCode, row.DefaultSurchargeRate, row.DefaultTaxRatePercent };
            row.Name = request.Name.Trim();
            row.LedgerCode = MasterNormalizationPolicy.Clean(request.LedgerCode);
            row.HsnCode = MasterNormalizationPolicy.Clean(request.HsnCode);
            row.DefaultSurchargeRate = request.DefaultSurchargeRate;
            row.DefaultTaxRatePercent = request.DefaultTaxRatePercent;
            row.IsActive = true;
            row.Version++;
            masters.Audit(user, "Update", "M03ChargeType", row.ChargeTypeId, before, row);
        }
        else
        {
            row = AddChargeType(user, request, "Create");
        }
        await db.SaveChangesAsync(ct);
        return row;
    }

    private static void ValidateChargeType(ChargeTypeWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 48 ||
            string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 100 ||
            request.HsnCode?.Trim().Length > 16 || request.LedgerCode?.Trim().Length > 64 ||
            request.DefaultSurchargeRate is < 0 or >= 100_000_000_000_000m ||
            request.DefaultTaxRatePercent is < 0 or > 100 ||
            (request.DefaultSurchargeRate is { } surcharge && decimal.Round(surcharge, 4) != surcharge) ||
            (request.DefaultTaxRatePercent is { } tax && decimal.Round(tax, 4) != tax))
            throw new ValidationException("Enter a charge code and name, valid HSN/SAC and ledger codes if supplied, and rates within the allowed range and precision.");
    }

    private M03ChargeType AddChargeType(M02User user, ChargeTypeWrite request, string action)
    {
        var row = new M03ChargeType
        {
            TenantId = user.TenantId,
            ChargeTypeId = Guid.NewGuid(),
            Code = request.Code.Trim().ToUpperInvariant(),
            Name = request.Name.Trim(),
            LedgerCode = MasterNormalizationPolicy.Clean(request.LedgerCode),
            HsnCode = MasterNormalizationPolicy.Clean(request.HsnCode),
            DefaultSurchargeRate = request.DefaultSurchargeRate,
            DefaultTaxRatePercent = request.DefaultTaxRatePercent
        };
        db.Add(row);
        masters.Audit(user, action, "M03ChargeType", row.ChargeTypeId, null, row);
        return row;
    }

    public async Task DeactivateChargeType(M02User user, Guid chargeTypeId, long version, CancellationToken ct)
    {
        await StageChargeTypeDeactivation(user, chargeTypeId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StageChargeTypeDeactivation(M02User user, Guid chargeTypeId, long version, string action, CancellationToken ct)
    {
        var row = await db.Set<M03ChargeType>().SingleOrDefaultAsync(x => x.ChargeTypeId == chargeTypeId, ct)
            ?? throw new KeyNotFoundException("Charge type was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, action, "M03ChargeType", chargeTypeId,
            new { isActive = true }, new { isActive = false });
    }

    public async Task ReplaceOnboardingAccounts(
        M02User user, long version, OnboardingAccountWrite[] accounts, CancellationToken ct)
    {
        if (accounts.Length > 50 || accounts.Any(x => string.IsNullOrWhiteSpace(x.Name) ||
            x.Name.Length > 100 || x.Kind is not ("Bank" or "Cash") ||
            x.AccountNumber?.Length > 64 || x.Ifsc?.Length > 11 || x.Upi?.Length > 100))
            throw new ValidationException("Check bank/cash account names, types and field lengths.");
        await onboarding.Mutate(version, "Update bank/cash accounts", user.UserId.ToString(), (_, setup) =>
        {
            setup.Accounts = accounts.Select(x =>
            {
                var name = x.Name.Trim();
                var existing = setup.Accounts.SingleOrDefault(a => a.Name == name && a.Kind == x.Kind);
                var accountNumber = MasterNormalizationPolicy.Clean(x.AccountNumber);
                if (accountNumber?.StartsWith("••••", StringComparison.Ordinal) == true)
                    accountNumber = existing?.AccountNumber
                        ?? throw new ValidationException("A masked account number can only be retained for the same account name and type.");
                return new Account(
                    name,
                    x.Kind,
                    MasterNormalizationPolicy.Clean(x.Upi),
                    accountNumber,
                    MasterNormalizationPolicy.Clean(x.Ifsc));
            }).ToList();
        });
    }

    public async Task<object> PreviewImport(
        M02User user, string entityType, ImportUploadFile file, CancellationToken ct)
    {
        if (string.Equals(entityType, FleetCommercialQueryHandlers.InitialSetupImportType,
                StringComparison.OrdinalIgnoreCase))
            return await PreviewInitialSetup(user, file, ct);
        var type = NormalizeImportType(entityType);
        if (file.Length is <= 0 or > 5_000_000)
            throw new ValidationException("Upload a non-empty Excel or CSV file no larger than 5 MB.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".xlsx" or ".csv"))
            throw new ValidationException("Only .xlsx and .csv import files are supported.");
        (List<ImportSourceRow> Rows, string[] Headers) parsed;
        try
        {
            parsed = extension == ".xlsx"
                ? await ReadXlsx(file.Content, type, ct)
                : await ReadCsv(file.Content, ct);
        }
        catch (Exception error) when (error is InvalidDataException or XmlException)
        {
            throw new ValidationException("The Excel workbook could not be read. Save a new .xlsx copy and upload it again.");
        }
        return (await PreviewImportRows(user, type, parsed.Rows, parsed.Headers, ct)).Response;
    }

    private async Task<(M03ImportBatch Batch, int Valid, List<M03ImportRowError> Errors, int Duplicates, object Response)> PreviewImportRows(
        M02User user, string type, List<ImportSourceRow> rows, string[] headers, CancellationToken ct, bool persist = true)
    {
        var productEdits = type == ProductEditImport;
        var paymentTermEdits = type == PaymentTermEditImport;
        var edits = productEdits || paymentTermEdits;
        var paymentTerms = type == "payment-terms";
        var units = type == "units";
        var conversions = type == "unit-conversions";
        var chargeTypes = type == "charge-types";
        var fleetImport = IsFleetImport(type);
        var linkedMaster = IsLinkedMasterImport(type) || fleetImport;
        var createOnly = IsCreateOnlyImport(type);
        if (edits) await RequireMasterEdit(user, ct);
        if (createOnly) await masters.RequireTenantWide(user, "masters.create", ct);
        if (productEdits && (rows.Count == 0 ||
            !new[] { "code", "name", "qualityreference", "rowreference" }.All(headers.Contains)))
            throw new ValidationException("Use the exported workbook with all four columns and at least one product row.");
        if (paymentTermEdits && (rows.Count == 0 ||
            !new[] { "name", "duedays", "rowreference" }.All(headers.Contains)))
            throw new ValidationException("Use the exported workbook with all three columns and at least one payment term row.");
        if (rows.Count > 5000)
            throw new ValidationException("A single import preview may contain up to 5,000 data rows.");
        var valid = new List<Dictionary<string, string>>();
        var editTargets = new HashSet<Guid>();
        var productChanges = new List<object>();
        var paymentTermChanges = new List<object>();
        var businessKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rowErrors = new List<M03ImportRowError>();
        var duplicateWarnings = new List<object>();
        var batchId = Guid.NewGuid();
        foreach (var source in rows)
        {
            var rowNumber = source.Number;
            var sourceRow = source.Fields;
            var row = productEdits
                ? sourceRow.Where(field => field.Key is "code" or "name" or "qualityreference" or "rowreference")
                    .ToDictionary()
                : paymentTermEdits ? sourceRow.Where(field => field.Key is "name" or "duedays" or "rowreference").ToDictionary()
                : paymentTerms ? sourceRow.Where(field => field.Key is "name" or "duedays").ToDictionary()
                : units ? sourceRow.Where(field => field.Key is "unitcode" or "name" or "symbol").ToDictionary()
                : conversions ? sourceRow.Where(field => field.Key is "fromunitcode" or "tounitcode" or "factor").ToDictionary()
                : chargeTypes ? sourceRow.Where(field => field.Key is "code" or "name" or "hsncode" or
                    "defaultsurchargerate" or "defaulttaxratepercent").ToDictionary()
                : type == "contacts" ? sourceRow.Where(field => field.Key is "party" or "site" or "name" or "role" or "email" or "mobile").ToDictionary()
                : type == "plants" ? sourceRow.Where(field => field.Key is "supplier" or "branch" or "name" or "address" or
                    "city" or "statecode" or "capacityperhour" or "grades").ToDictionary()
                : fleetImport ? FleetFields(type, sourceRow)
                : sourceRow;
            try
            {
                if (productEdits)
                {
                    var product = await ResolveProductEdit(user, row, ct);
                    if (!editTargets.Add(product.ProductId))
                        throw new ValidationException("The product appears more than once in the workbook.");
                    var name = ImportValue(row, "name");
                    var qualityReference = ImportValue(row, "qualityreference");
                    if (product.Name != name || product.QualityReference != qualityReference)
                        productChanges.Add(new
                        {
                            rowNumber, product.Code, previousName = product.Name, name,
                            previousQualityReference = product.QualityReference, qualityReference
                        });
                    valid.Add(row);
                    continue;
                }
                if (paymentTermEdits)
                {
                    var (term, edit) = await ResolvePaymentTermEdit(user, row, ct);
                    if (!editTargets.Add(term.PaymentTermId))
                        throw new ValidationException("The payment term appears more than once in the workbook.");
                    if (!businessKeys.Add(edit.Name))
                        throw new ValidationException("The workbook assigns the same name to multiple payment terms.");
                    if (term.Name != edit.Name || term.DueDays != edit.DueDays)
                        paymentTermChanges.Add(new
                        {
                            rowNumber, previousName = term.Name, edit.Name,
                            previousDueDays = term.DueDays, edit.DueDays
                        });
                    valid.Add(row);
                    continue;
                }
                if (linkedMaster)
                {
                    var (key, exists) = fleetImport
                        ? await PreviewFleetImport(type, row, ct) : await PreviewLinkedMaster(type, row, ct);
                    if (!businessKeys.Add(key))
                        throw new ValidationException("This master appears more than once in the workbook.");
                    if (exists)
                        duplicateWarnings.Add(new { row = rowNumber, message = "An existing record matches this row." });
                    valid.Add(row);
                    continue;
                }
                await ValidateImportRow(type, row, ct);
                var businessKey = type switch
                {
                    "units" => ImportValue(row, "unitcode"),
                    "unit-conversions" => $"{ImportValue(row, "fromunitcode")}:{ImportValue(row, "tounitcode")}",
                    "payment-terms" => ImportValue(row, "name"),
                    "charge-types" => ImportValue(row, "code"),
                    "products" => ProductImportKey(row),
                    _ => null
                };
                if (businessKey is not null && !businessKeys.Add(businessKey))
                    throw new ValidationException("This master appears more than once in the workbook.");
                var duplicates = await ImportDuplicates(type, row, ct);
                if ((type is "customers" or "suppliers") && duplicates.Length > 1)
                    throw new ValidationException(AmbiguousPartyImportMessage);
                if (type == "products" && duplicates.Length > 1)
                    throw new ValidationException(AmbiguousProductImportMessage);
                if (duplicates.Length > 0)
                    duplicateWarnings.Add(new { row = rowNumber, existing = duplicates });
                valid.Add(row);
            }
            catch (Exception error) when (error is ValidationException or FormatException or KeyNotFoundException or
                                          JsonException or OverflowException)
            {
                rowErrors.Add(new M03ImportRowError
                {
                    TenantId = user.TenantId,
                    RowErrorId = Guid.NewGuid(),
                    BatchId = batchId,
                    RowNumber = rowNumber,
                    Message = error.Message,
                    RowJson = edits || linkedMaster ? "{}" : JsonSerializer.Serialize(row)
                });
            }
        }
        var batch = new M03ImportBatch
        {
            TenantId = user.TenantId,
            BatchId = batchId,
            EntityType = type,
            Status = "Preview",
            SnapshotJson = JsonSerializer.Serialize(valid),
            CreatedAt = DateTimeOffset.UtcNow
        };
        if (persist)
        {
            db.Add(batch);
            db.AddRange(rowErrors);
            masters.Audit(user, "Preview", "M03ImportBatch", batch.BatchId, null,
                new { batch.EntityType, validRows = valid.Count, errorRows = rowErrors.Count });
            await db.SaveChangesAsync(ct);
        }
        return (batch, valid.Count, rowErrors, duplicateWarnings.Count, new
        {
            batch.BatchId,
            batch.EntityType,
            validRows = valid.Count,
            errorRows = linkedMaster ? rowErrors.Select(error => new { error.RowNumber, error.Message }).ToArray() : (object)rowErrors,
            duplicateWarnings,
            productChanges,
            paymentTermChanges,
            duplicateHandlingOptions = edits ? new[] { "edit" } : createOnly ? new[] { "skip" } : new[] { "skip", "update" }
        });
    }

    public async Task<object> ConfirmImport(
        M02User user, Guid batchId, ConfirmImportWrite request, CancellationToken ct)
    {
        var batch = await db.Set<M03ImportBatch>().SingleOrDefaultAsync(x => x.BatchId == batchId, ct)
            ?? throw new KeyNotFoundException("Import batch was not found.");
        if (batch.EntityType == FleetCommercialQueryHandlers.InitialSetupImportType)
            return await ConfirmInitialSetup(user, batch, request, ct);
        var edits = batch.EntityType is ProductEditImport or PaymentTermEditImport;
        var productImport = batch.EntityType == "products";
        if (productImport)
        {
            await masters.RequireTenantWide(user, "masters.create", ct);
            if (request.DuplicateHandling == "update")
                await masters.RequireTenantWide(user, "masters.edit", ct);
        }
        if (productImport && batch.Status == "Confirmed")
        {
            if (request.DuplicateHandling is not ("skip" or "update"))
                throw new ValidationException("Choose duplicate handling: skip or update.");
            var previous = JsonSerializer.Deserialize<ImportBatchData>(batch.SnapshotJson)!;
            var createdProducts = previous.Undo.Count(item => item.Created);
            return ImportConfirmation(batch, createdProducts, previous.Undo.Length - createdProducts,
                previous.Rows.Length - previous.Undo.Length);
        }
        if (IsCreateOnlyImport(batch.EntityType))
        {
            await masters.RequireTenantWide(user, "masters.create", ct);
            if (request.DuplicateHandling != "skip")
                throw new ValidationException("This import can only skip existing records.");
            if (batch.Status == "Confirmed")
            {
                var previous = JsonSerializer.Deserialize<ImportBatchData>(batch.SnapshotJson)!;
                return ImportConfirmation(batch, previous.Undo.Length, 0, previous.Rows.Length - previous.Undo.Length);
            }
        }
        if (edits)
        {
            await RequireMasterEdit(user, ct);
            if (request.DuplicateHandling != "edit")
                throw new ValidationException("Use the edit workbook option to confirm these master changes.");
            if (batch.Status == "Confirmed")
            {
                var previous = JsonSerializer.Deserialize<ImportBatchData>(batch.SnapshotJson)!;
                return ImportConfirmation(batch, 0, previous.Undo.Length, previous.Rows.Length - previous.Undo.Length);
            }
            if (await db.Set<M03ImportRowError>().AnyAsync(error => error.BatchId == batchId, ct))
                throw new ValidationException("Resolve all workbook errors and upload it again before confirming changes.");
        }
        else if (request.DuplicateHandling is not ("skip" or "update"))
            throw new ValidationException("Choose duplicate handling: skip or update.");
        if (batch.Status != "Preview")
            throw new ValidationException("Only an unconfirmed import preview can be confirmed.");
        var rows = JsonSerializer.Deserialize<Dictionary<string, string>[]>(batch.SnapshotJson) ?? [];
        await using var linkedTransaction = (IsLinkedMasterImport(batch.EntityType) || IsFleetImport(batch.EntityType) ||
            productImport || batch.EntityType == PaymentTermEditImport) &&
            db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        if (batch.EntityType == "sites")
        {
            foreach (var row in rows)
                await ValidateSiteImportReferences(row, ct);
        }
        var undo = new List<ImportUndoItem>();
        var created = 0;
        var updated = 0;
        var skipped = 0;
        var orderedRows = productImport ? rows.OrderBy(row => ImportValue(row, "code").Length == 0) : rows.AsEnumerable();
        foreach (var row in orderedRows)
        {
            switch (batch.EntityType)
            {
                case "contacts":
                case "plants":
                case "equipment":
                case "vehicles":
                case "drivers":
                case "transporters":
                    var item = IsFleetImport(batch.EntityType) ? await StageFleetImport(user, batch.EntityType, row, ct) :
                        await StageLinkedMasterImport(user, batch.EntityType, row, ct);
                    if (item is null) skipped++;
                    else
                    {
                        undo.Add(item);
                        created++;
                    }
                    break;
                case ProductEditImport:
                    await ApplyProductEdit(user, row, undo, ct);
                    break;
                case PaymentTermEditImport:
                    await ApplyPaymentTermEdit(user, row, undo, ct);
                    break;
                case "charge-types":
                    var charge = ReadChargeType(row);
                    if (await db.Set<M03ChargeType>().AnyAsync(type => type.Code == charge.Code, ct))
                    {
                        skipped++;
                        break;
                    }
                    var addedCharge = AddChargeType(user, charge, "ImportCreate");
                    undo.Add(new ImportUndoItem("charge-type", addedCharge.ChargeTypeId, true, addedCharge.Version, null));
                    created++;
                    break;
                case "units":
                    var unit = ReadUnit(row);
                    var unitCode = ValidateUnit(unit);
                    if (await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == unitCode, ct))
                    {
                        skipped++;
                        break;
                    }
                    var addedUnit = AddUnit(user, unit, unitCode, "ImportCreate");
                    undo.Add(new ImportUndoItem("unit", Guid.Empty, true, addedUnit.Version, null, unitCode));
                    created++;
                    break;
                case "unit-conversions":
                    var (from, to, factor) = await ValidateConversion(ReadConversion(row), ct);
                    if (await ConversionExists(from, to, ct))
                    {
                        skipped++;
                        break;
                    }
                    var conversion = AddConversion(user, from, to, factor, "ImportCreate");
                    undo.Add(new ImportUndoItem("unit-conversion", conversion.ConversionId, true, conversion.Version, null));
                    created++;
                    break;
                case "payment-terms":
                    var term = ReadPaymentTerm(row);
                    if (await PaymentTermExists(term.Name, ct))
                    {
                        skipped++;
                        break;
                    }
                    var addedTerm = AddPaymentTerm(user, term, "ImportCreate");
                    undo.Add(new ImportUndoItem("payment-term", addedTerm.PaymentTermId, true, addedTerm.Version, null));
                    created++;
                    break;
                case "customers":
                case "suppliers":
                    (created, updated, skipped) = await ImportPartyRow(batch.EntityType, row,
                        request.DuplicateHandling, user, undo, created, updated, skipped, ct);
                    break;
                case "products":
                    (created, updated, skipped) = await ImportProductRow(row,
                        request.DuplicateHandling, user, undo, created, updated, skipped, ct);
                    break;
                case "sites":
                    (created, updated, skipped) = await ImportSiteRow(row,
                        request.DuplicateHandling, user, undo, created, updated, skipped, ct);
                    break;
            }
        }
        if (edits)
        {
            updated = undo.Count;
            skipped = rows.Length - updated;
        }
        batch.Status = "Confirmed";
        batch.ConfirmedAt = DateTimeOffset.UtcNow;
        batch.Version++;
        batch.SnapshotJson = JsonSerializer.Serialize(new ImportBatchData(rows, undo.ToArray()));
        masters.Audit(user, "Confirm", "M03ImportBatch", batchId, new { status = "Preview" },
            new { batch.Status, created, updated, skipped });
        await db.SaveChangesAsync(ct);
        if (linkedTransaction is not null) await linkedTransaction.CommitAsync(ct);
        return ImportConfirmation(batch, created, updated, skipped);
    }

    private static object ImportConfirmation(M03ImportBatch batch, int created, int updated, int skipped) =>
        new
        {
            batch.BatchId,
            batch.Status,
            created,
            updated,
            skipped,
            undoUntil = batch.ConfirmedAt?.AddHours(24)
        };

    public async Task<object> UndoImport(M02User user, Guid batchId, CancellationToken ct)
    {
        var batch = await db.Set<M03ImportBatch>().SingleOrDefaultAsync(x => x.BatchId == batchId, ct)
            ?? throw new KeyNotFoundException("Import batch was not found.");
        if (batch.EntityType == FleetCommercialQueryHandlers.InitialSetupImportType)
            throw new ValidationException("Review and correct each imported master through its authorized workflow.");
        if (batch.EntityType is ProductEditImport or PaymentTermEditImport) await RequireMasterEdit(user, ct);
        if (IsCreateOnlyImport(batch.EntityType))
            await masters.RequireTenantWide(user, "masters.deactivate", ct);
        if (batch.Status != "Confirmed" || batch.ConfirmedAt is null ||
            batch.ConfirmedAt.Value.AddHours(24) < DateTimeOffset.UtcNow)
            throw new ValidationException("A confirmed batch can only be undone within 24 hours.");
        var data = JsonSerializer.Deserialize<ImportBatchData>(batch.SnapshotJson)
            ?? throw new ValidationException("The import undo snapshot is unavailable.");
        await using var linkedTransaction = (IsLinkedMasterImport(batch.EntityType) || batch.EntityType == PaymentTermEditImport) &&
            db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct) : null;
        foreach (var item in data.Undo.Reverse())
        {
            switch (item.EntityType)
            {
                case "payment-term-edit":
                    await UndoPaymentTermEdit(user, item, ct);
                    continue;
                case "contact":
                    await StageContactDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "plant":
                    await StagePlantDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "equipment":
                    await StageEquipmentDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "vehicle":
                    if (await db.Set<M03Driver>().AnyAsync(driver => driver.VehicleId == item.Id && driver.IsActive, ct))
                        throw new ValidationException("Undo the assigned driver before undoing this vehicle.");
                    if (await db.Set<M08Trip>().AnyAsync(trip => trip.VehicleId == item.Id, ct))
                        throw new ValidationException("A delivery trip uses this vehicle. The import cannot be undone.");
                    await StageVehicleDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "driver":
                    if (await db.Set<M08Trip>().AnyAsync(trip => trip.DriverId == item.Id, ct))
                        throw new ValidationException("A delivery trip uses this driver. The import cannot be undone.");
                    await StageDriverDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "unit":
                    await StageUnitDeactivation(user, item.BusinessKey!, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "unit-conversion":
                    await StageConversionDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "charge-type":
                    await StageChargeTypeDeactivation(user, item.Id, item.ExpectedVersion, "UndoImport", ct);
                    continue;
                case "payment-term":
                    var term = await db.Set<M03PaymentTerm>().SingleOrDefaultAsync(x => x.PaymentTermId == item.Id, ct)
                        ?? throw new ValidationException("An imported payment term is no longer available for undo.");
                    if (term.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                    term.IsActive = false;
                    term.Version++;
                    break;
                case "party":
                    var party = await db.Set<M03Party>().SingleOrDefaultAsync(x => x.PartyId == item.Id, ct)
                        ?? throw new ValidationException("An imported party is no longer available for undo.");
                    if (item.Created)
                    {
                        if (party.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        party.IsActive = false;
                        party.CreditStatus = "Inactive";
                        party.Version++;
                    }
                    else if (item.BeforeJson is not null)
                    {
                        if (party.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        var before = JsonSerializer.Deserialize<ImportPartyUndo>(item.BeforeJson)
                            ?? throw new ValidationException("The imported party undo snapshot is invalid.");
                        db.Entry(party).CurrentValues.SetValues(before.Party);
                        party.Version = item.ExpectedVersion + 1;
                        party.UpdatedAt = DateTimeOffset.UtcNow;
                        var existingRoles = await db.Set<M03PartyRole>()
                            .Where(x => x.PartyId == party.PartyId).ToListAsync(ct);
                        db.RemoveRange(existingRoles.Where(x => !before.Roles.Contains(x.RoleCode)));
                        foreach (var role in before.Roles.Where(code => existingRoles.All(x => x.RoleCode != code)))
                            db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = party.PartyId, RoleCode = role });
                    }
                    break;
                case "product":
                    var product = await db.Set<M03Product>().SingleOrDefaultAsync(x => x.ProductId == item.Id, ct)
                        ?? throw new ValidationException("An imported product is no longer available for undo.");
                    if (item.Created)
                    {
                        if (product.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        product.IsActive = false;
                        product.Version++;
                    }
                    else if (item.BeforeJson is not null)
                    {
                        if (product.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        db.Entry(product).CurrentValues.SetValues(
                            JsonSerializer.Deserialize<M03Product>(item.BeforeJson)!);
                        product.Version = item.ExpectedVersion + 1;
                        product.UpdatedAt = DateTimeOffset.UtcNow;
                    }
                    break;
                case "site":
                    var site = await db.Set<M03Site>().SingleOrDefaultAsync(x => x.SiteId == item.Id, ct)
                        ?? throw new ValidationException("An imported site is no longer available for undo.");
                    if (item.Created)
                    {
                        if (site.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        site.Status = "Inactive";
                        site.Version++;
                    }
                    else if (item.BeforeJson is not null)
                    {
                        if (site.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
                        db.Entry(site).CurrentValues.SetValues(
                            JsonSerializer.Deserialize<M03Site>(item.BeforeJson)!);
                        site.Version = item.ExpectedVersion + 1;
                        site.UpdatedAt = DateTimeOffset.UtcNow;
                    }
                    break;
            }
            masters.Audit(user, "UndoImport", item.EntityType, item.Id, null,
                new { batchId, item.Created, item.BeforeJson });
        }
        batch.Status = "Undone";
        batch.UndoneAt = DateTimeOffset.UtcNow;
        batch.Version++;
        masters.Audit(user, "Undo", "M03ImportBatch", batchId, new { status = "Confirmed" },
            new { batch.Status });
        await db.SaveChangesAsync(ct);
        if (linkedTransaction is not null) await linkedTransaction.CommitAsync(ct);
        return new { batch.BatchId, batch.Status, batch.UndoneAt };
    }

    private static bool IsCreateOnlyImport(string type) =>
        type is "payment-terms" or "units" or "unit-conversions" or "charge-types" ||
        IsLinkedMasterImport(type) || IsFleetImport(type);

    private static string NormalizeImportType(string entityType) => entityType.Trim().ToLowerInvariant() switch
    {
        "customers" or "customer" => "customers",
        "suppliers" or "supplier" => "suppliers",
        "sites" or "site" => "sites",
        "products" or "product" => "products",
        "payment-terms" => "payment-terms",
        "units" => "units",
        "unit-conversions" => "unit-conversions",
        "charge-types" => "charge-types",
        "contacts" => "contacts",
        "plants" => "plants",
        "equipment" => "equipment",
        "vehicles" => "vehicles",
        "drivers" => "drivers",
        "transporters" or "transporter" => "transporters",
        ProductEditImport => ProductEditImport,
        PaymentTermEditImport => PaymentTermEditImport,
        _ => throw new ValidationException("Choose a supported master import type.")
    };

    private static async Task<(List<ImportSourceRow> Rows, string[] Headers)> ReadCsv(
        Stream stream, CancellationToken ct)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, true, 1024, leaveOpen: true);
        var text = await reader.ReadToEndAsync(ct);
        var records = ParseCsv(text);
        if (records.Count < 2)
            throw new ValidationException("The import file must include a header and at least one data row.");
        var headers = records[0].Select(NormalizeHeader).ToArray();
        if (headers.Any(string.IsNullOrWhiteSpace) || headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
            throw new ValidationException("The file has an empty or duplicate column heading.");
        return (records.Skip(1).Select((row, index) => (Row: row, Number: index + 2))
            .Where(record => record.Row.Any(value => !string.IsNullOrWhiteSpace(value)))
            .Select(record => new ImportSourceRow(record.Number, MapImportRow(headers, record.Row))).ToList(), headers);
    }

    public static async Task<(int RowNumber, Dictionary<string, string> Values)[]> ReadSupplierOfferWorkbook(Stream stream, CancellationToken ct)
    {
        var (rows, _) = await ReadXlsx(stream, "Data", ct);
        return rows.Select(row => (row.Number, row.Fields)).ToArray();
    }

    private static async Task<(List<ImportSourceRow> Rows, string[] Headers)> ReadXlsx(
        Stream stream, string type, CancellationToken ct, bool allowEmpty = false)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
        var worksheet = await SelectImportWorksheet(archive, type, ct);
        if (worksheet.Length > 20_000_000)
            throw new ValidationException("The first worksheet expands beyond the allowed import size.");
        var strings = new List<string>();
        if (archive.GetEntry("xl/sharedStrings.xml") is { } sharedEntry)
        {
            if (sharedEntry.Length > 20_000_000)
                throw new ValidationException("The workbook shared strings exceed the allowed import size.");
            await using var sharedStream = sharedEntry.Open();
            var shared = await XDocument.LoadAsync(sharedStream, LoadOptions.None, ct);
            strings = shared.Descendants().Where(x => x.Name.LocalName == "si")
                .Select(item => string.Concat(item.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value)))
                .ToList();
        }
        await using var sheetStream = worksheet.Open();
        var document = await XDocument.LoadAsync(sheetStream, LoadOptions.None, ct);
        var records = document.Descendants().Where(x => x.Name.LocalName == "row")
            .Select((row, index) => (
                Number: int.TryParse((string?)row.Attribute("r"), out var number) && number is >= 1 and <= 1_048_576
                    ? number : index + 1,
                Cells: row.Elements().Where(cell => cell.Name.LocalName == "c")
                    .ToDictionary(cell => ColumnIndex((string?)cell.Attribute("r") ?? ""),
                        cell => XlsxCellValue(cell, strings))))
            .Where(row => row.Cells.Count > 0).ToList();
        if (records.Count == 0 || (!allowEmpty && records.Count == 1))
            throw new ValidationException("The workbook must include a header and at least one data row.");
        var headerCells = records[0].Cells;
        var maxColumn = headerCells.Keys.Max();
        var headers = Enumerable.Range(0, maxColumn + 1)
            .Select(index => NormalizeHeader(headerCells.GetValueOrDefault(index, ""))).ToArray();
        if (headers.Any(string.IsNullOrWhiteSpace) || headers.Distinct(StringComparer.Ordinal).Count() != headers.Length)
            throw new ValidationException("The workbook has an empty or duplicate column heading.");
        return (records.Skip(1).Where(row => row.Cells.Values.Any(x => !string.IsNullOrWhiteSpace(x)))
            .Select(row => new ImportSourceRow(row.Number, MapImportRow(headers,
                Enumerable.Range(0, headers.Length).Select(index => row.Cells.GetValueOrDefault(index, "")).ToArray())))
            .ToList(), headers);
    }

    private static async Task<ZipArchiveEntry> SelectImportWorksheet(ZipArchive archive, string type, CancellationToken ct)
    {
        const string workbookPath = "xl/workbook.xml";
        const string relationshipsPath = "xl/_rels/workbook.xml.rels";
        const string firstSheet = "xl/worksheets/sheet1.xml";
        if (archive.GetEntry(workbookPath) is not { } workbookEntry)
            return archive.GetEntry(firstSheet) ?? throw new ValidationException("The workbook must contain a first worksheet.");
        if (workbookEntry.Length > 1_000_000)
            throw new ValidationException("The workbook definition exceeds the allowed size.");

        XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        XNamespace documentRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace packageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        await using var workbookStream = workbookEntry.Open();
        var workbook = await XDocument.LoadAsync(workbookStream, LoadOptions.None, ct);
        var sheets = workbook.Descendants(spreadsheet + "sheet").ToArray();
        var namedSheet = sheets.FirstOrDefault(sheet => string.Equals((string?)sheet.Attribute("name"), type,
            StringComparison.OrdinalIgnoreCase));
        if (namedSheet is null)
        {
            var hasSetupSheets = sheets.Any(sheet => (string?)sheet.Attribute("name") is
                "customers" or "suppliers" or "transporters" or "sites" or "products" or "units" or "unit-conversions" or
                "payment-terms" or "charge-types" or "contacts" or "plants");
            if (hasSetupSheets)
                throw new ValidationException("This setup workbook does not contain a sheet for the selected import.");
            return archive.GetEntry(firstSheet) ?? throw new ValidationException("The workbook must contain a first worksheet.");
        }

        if (archive.GetEntry(relationshipsPath) is not { Length: <= 1_000_000 } relationshipsEntry)
            throw new ValidationException("The workbook sheet configuration is missing or exceeds the allowed size.");
        await using var relationshipsStream = relationshipsEntry.Open();
        var relationships = await XDocument.LoadAsync(relationshipsStream, LoadOptions.None, ct);
        var id = (string?)namedSheet.Attribute(documentRelationships + "id");
        var relationship = relationships.Descendants(packageRelationships + "Relationship")
            .FirstOrDefault(entry => id is not null && (string?)entry.Attribute("Id") == id &&
                (string?)entry.Attribute("Type") == documentRelationships.NamespaceName + "/worksheet" &&
                (string?)entry.Attribute("TargetMode") != "External");
        var path = (string?)relationship?.Attribute("Target") ?? "";
        if (path.StartsWith('/')) path = path[1..];
        else path = "xl/" + path;
        if (!Regex.IsMatch(path, @"\Axl/worksheets/[a-zA-Z0-9_-]+\.xml\z", RegexOptions.IgnoreCase) ||
            archive.GetEntry(path) is not { } sheetEntry)
            throw new ValidationException("The selected worksheet could not be read.");
        return sheetEntry;
    }

    private static string XlsxCellValue(XElement cell, IReadOnlyList<string> shared)
    {
        if (cell.Elements().Any(element => element.Name.LocalName == "f"))
            throw new ValidationException("The import sheet contains a formula. Paste values before uploading.");
        var type = (string?)cell.Attribute("t");
        if (type == "inlineStr")
            return string.Concat(cell.Descendants().Where(x => x.Name.LocalName == "t").Select(x => x.Value));
        var value = cell.Elements().FirstOrDefault(x => x.Name.LocalName == "v")?.Value ?? "";
        if (type == "s" && int.TryParse(value, out var index) && index >= 0 && index < shared.Count)
            return shared[index];
        return value;
    }

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        foreach (var character in reference.TakeWhile(char.IsAsciiLetter))
        {
            index = index * 26 + char.ToUpperInvariant(character) - 'A' + 1;
            if (index > 16_384)
                throw new ValidationException("A workbook cell is outside the Excel column range.");
        }
        if (index == 0) throw new ValidationException("A workbook cell has an invalid reference.");
        return index - 1;
    }

    private static List<string[]> ParseCsv(string text)
    {
        var records = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (quoted)
            {
                if (character == '"' && index + 1 < text.Length && text[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"') quoted = false;
                else field.Append(character);
            }
            else if (character == '"' && field.Length == 0) quoted = true;
            else if (character == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                if (character == '\r' && index + 1 < text.Length && text[index + 1] == '\n') index++;
                row.Add(field.ToString());
                field.Clear();
                records.Add(row.ToArray());
                row.Clear();
            }
            else field.Append(character);
        }
        if (quoted) throw new ValidationException("The CSV file contains an unclosed quoted field.");
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            records.Add(row.ToArray());
        }
        return records;
    }

    private static string NormalizeHeader(string header) =>
        header.Trim().TrimStart('\uFEFF').ToLowerInvariant();

    private static Dictionary<string, string> MapImportRow(string[] headers, string[] values)
    {
        var row = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < headers.Length; index++)
            row[headers[index]] = index < values.Length ? values[index].Trim() : "";
        return row;
    }

    private static string ImportValue(Dictionary<string, string> row, string key) =>
        row.TryGetValue(key, out var value) ? value.Trim() : "";

    private async Task ValidateImportRow(string type, Dictionary<string, string> row, CancellationToken ct)
    {
        switch (type)
        {
            case "payment-terms":
                _ = ReadPaymentTerm(row);
                break;
            case "charge-types":
                row["code"] = ReadChargeType(row).Code;
                break;
            case "units":
                row["unitcode"] = ValidateUnit(ReadUnit(row));
                break;
            case "unit-conversions":
                var (from, to, factor) = await ValidateConversion(ReadConversion(row), ct);
                row["fromunitcode"] = from;
                row["tounitcode"] = to;
                row["factor"] = factor.ToString(CultureInfo.InvariantCulture);
                break;
            case "customers":
            case "suppliers":
                if (string.IsNullOrWhiteSpace(ImportValue(row, "legalname")))
                    throw new ValidationException("Legal name is required.");
                if (ImportValue(row, "legalname").Length > 200)
                    throw new ValidationException("Legal name must be at most 200 characters.");
                var gstin = ImportValue(row, "gstin");
                var pan = ImportValue(row, "pan");
                if (gstin.Length > 0)
                {
                    var normalized = MasterNormalizationPolicy.NormalizeGstin(gstin);
                    var normalizedPan = MasterNormalizationPolicy.NormalizePan(pan);
                    if (normalizedPan is not null && normalized.Substring(2, 10) != normalizedPan)
                        throw new ValidationException("The PAN does not match the PAN encoded in the GSTIN.");
                    row["gstin"] = normalized;
                }
                else _ = MasterNormalizationPolicy.NormalizePan(pan);
                if (ImportValue(row, "statecode").Length > 0)
                    _ = MasterNormalizationPolicy.NormalizeState(ImportValue(row, "statecode"));
                if (ImportValue(row, "creditlimit").Length > 0 &&
                    (!decimal.TryParse(ImportValue(row, "creditlimit"), NumberStyles.Number,
                        CultureInfo.InvariantCulture, out var limit) || limit < 0))
                    throw new ValidationException("Credit limit must be a non-negative decimal.");
                if (ImportValue(row, "creditdays").Length > 0 &&
                    (!int.TryParse(ImportValue(row, "creditdays"), out var days) || days < 0 || days > 3650))
                    throw new ValidationException("Credit days must be between 0 and 3650.");
                if (ImportValue(row, "udyamnumber").Length > 0 &&
                    !Regex.IsMatch(ImportValue(row, "udyamnumber").Trim().ToUpperInvariant(),
                        "^UDYAM-[A-Z]{2}-[0-9]{2}-[0-9]{7}$"))
                    throw new ValidationException("Udyam number must use UDYAM-XX-00-0000000 format.");
                break;
            case "products":
                foreach (var required in new[] { "name", "category", "hsncode", "baseunitcode" })
                    if (string.IsNullOrWhiteSpace(ImportValue(row, required)))
                        throw new ValidationException($"{required} is required.");
                var category = ImportValue(row, "category");
                var attributes = string.IsNullOrWhiteSpace(ImportValue(row, "categoryattributesjson"))
                    ? "{}" : ImportValue(row, "categoryattributesjson");
                row["categoryattributesjson"] = MasterNormalizationPolicy.NormalizeProductAttributes(category, attributes);
                var unit = MasterNormalizationPolicy.NormalizeUnitCode(ImportValue(row, "baseunitcode"));
                ValidateProduct(new ProductWrite(ImportValue(row, "code"), ImportValue(row, "name"), category,
                    ImportValue(row, "hsncode"), unit, attributes, ImportValue(row, "qualityreference"), false, 0));
                if (!await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == unit && x.IsActive, ct))
                    throw new ValidationException($"Base unit {unit} is not configured.");
                row["baseunitcode"] = unit;
                break;
            case "sites":
                await ValidateSiteImportReferences(row, ct);
                foreach (var required in new[] { "name", "address", "city", "statecode" })
                    if (string.IsNullOrWhiteSpace(ImportValue(row, required)))
                        throw new ValidationException($"{required} is required.");
                _ = MasterNormalizationPolicy.NormalizeState(ImportValue(row, "statecode"));
                if (ImportValue(row, "gstin").Length > 0)
                    row["gstin"] = MasterNormalizationPolicy.NormalizeGstin(ImportValue(row, "gstin"));
                var latitude = ParseNullableDecimal(ImportValue(row, "latitude"));
                var longitude = ParseNullableDecimal(ImportValue(row, "longitude"));
                if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
                    throw new ValidationException("Site coordinates are outside the valid latitude/longitude range.");
                break;
        }
    }

    private async Task ValidateSiteImportReferences(Dictionary<string, string> row, CancellationToken ct)
    {
        var activeCustomers = db.Set<M03Party>().Where(party => party.IsActive &&
            db.Set<M03PartyRole>().Any(role => role.PartyId == party.PartyId && role.RoleCode == "Customer"));
        var customerIdText = ImportValue(row, "customerpartyid");
        Guid customerId;
        if (customerIdText.Length > 0)
        {
            if (!Guid.TryParse(customerIdText, out customerId) ||
                !await activeCustomers.AnyAsync(party => party.PartyId == customerId, ct))
                throw new ValidationException("Select an active customer in this company.");
        }
        else
        {
            var customer = ImportValue(row, "customer").Trim();
            if (customer.Length == 0)
                throw new ValidationException("Enter the customer's GSTIN, legal name or trading name.");
            var gstin = customer.ToUpperInvariant();
            var name = customer.ToLowerInvariant();
            var matches = await activeCustomers.Where(party => party.Gstin == gstin ||
                    party.LegalName.ToLower() == name || (party.TradeName != null && party.TradeName.ToLower() == name))
                .Select(party => party.PartyId).Take(2).ToArrayAsync(ct);
            if (matches.Length != 1)
                throw new ValidationException(matches.Length == 0
                    ? "No active customer matches. Check the value or create the customer first."
                    : "More than one customer matches. Enter a unique GSTIN or customer name.");
            customerId = matches[0];
        }
        row["customerpartyid"] = customerId.ToString();

        var branchIdText = ImportValue(row, "branchid");
        var branchName = ImportValue(row, "branch").Trim();
        if (branchIdText.Length == 0 && branchName.Length == 0)
            return;
        var branches = Berynx.Infrastructure.Persistence.OnboardingStore.Decode(await onboarding.Current()).Branches;
        if (branchIdText.Length > 0)
        {
            if (!Guid.TryParse(branchIdText, out var branchId) || !branches.Any(branch => branch.Id == branchId))
                throw new ValidationException("Select a branch configured in this company.");
            return;
        }
        var branchMatches = branches.Where(branch => string.Equals(branch.Name, branchName,
            StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
        if (branchMatches.Length != 1)
            throw new ValidationException(branchMatches.Length == 0
                ? "No branch matches. Check the branch name in Company Setup."
                : "More than one branch matches. Use a unique branch name in Company Setup.");
        row["branchid"] = branchMatches[0].Id.ToString();
    }

    private async Task<object[]> ImportDuplicates(string type, Dictionary<string, string> row, CancellationToken ct)
    {
        if (type == "payment-terms")
        {
            var name = ImportValue(row, "name");
            return await PaymentTermExists(name, ct) ? [new { name }] : [];
        }
        if (type == "units")
        {
            var code = ImportValue(row, "unitcode");
            return await db.Set<M03Unit>().AnyAsync(unit => unit.UnitCode == code, ct) ? [new { code }] : [];
        }
        if (type == "charge-types")
        {
            var code = ImportValue(row, "code");
            return await db.Set<M03ChargeType>().AnyAsync(charge => charge.Code == code, ct) ? [new { code }] : [];
        }
        if (type == "unit-conversions")
        {
            var from = ImportValue(row, "fromunitcode");
            var to = ImportValue(row, "tounitcode");
            return await ConversionExists(from, to, ct) ? [new { from, to }] : [];
        }
        if (type is "customers" or "suppliers")
        {
            var name = ImportValue(row, "legalname");
            var gstin = ImportValue(row, "gstin");
            var pan = ImportValue(row, "pan").ToUpperInvariant();
            var city = ImportValue(row, "city");
            var parties = await db.Set<M03Party>().AsNoTracking().Where(x => x.IsActive &&
                    ((!string.IsNullOrEmpty(gstin) && x.Gstin == gstin) ||
                     (!string.IsNullOrEmpty(pan) && x.Pan == pan) ||
                     (!string.IsNullOrEmpty(city) && x.City != null &&
                      x.City.ToLower() == city.ToLower() && x.LegalName.ToLower() == name.ToLower())))
                .Select(x => new { x.PartyId, x.LegalName, x.Gstin, x.Pan, x.City })
                .ToListAsync(ct);
            return parties.Cast<object>().ToArray();
        }
        if (type == "products")
        {
            var code = ImportValue(row, "code").ToUpperInvariant();
            var products = await MatchImportProducts(row, code).AsNoTracking()
                .Select(x => new { x.ProductId, x.Code, x.Name }).ToListAsync(ct);
            return products.Cast<object>().ToArray();
        }
        if (type == "sites" && Guid.TryParse(ImportValue(row, "customerpartyid"), out var customerId))
        {
            var sites = await db.Set<M03Site>().AsNoTracking().Where(x =>
                    x.CustomerPartyId == customerId && x.Name.ToLower() == ImportValue(row, "name").ToLower())
                .Select(x => new { x.SiteId, x.CustomerPartyId, x.Name }).ToListAsync(ct);
            return sites.Cast<object>().ToArray();
        }
        return [];
    }

    private static UnitWrite ReadUnit(Dictionary<string, string> row) =>
        new(ImportValue(row, "unitcode"), ImportValue(row, "name"), ImportValue(row, "symbol"));

    private static ChargeTypeWrite ReadChargeType(Dictionary<string, string> row)
    {
        var request = new ChargeTypeWrite(ImportValue(row, "code").ToUpperInvariant(), ImportValue(row, "name"),
            null, ImportValue(row, "hsncode"), ParseNullableDecimal(ImportValue(row, "defaultsurchargerate")),
            ParseNullableDecimal(ImportValue(row, "defaulttaxratepercent")), 0);
        ValidateChargeType(request);
        return request;
    }

    private static ConversionWrite ReadConversion(Dictionary<string, string> row) =>
        new(ImportValue(row, "fromunitcode"), ImportValue(row, "tounitcode"),
            ParseNullableDecimal(ImportValue(row, "factor")) ?? throw new ValidationException("Enter a conversion factor."));

    private Task<bool> ConversionExists(string from, string to, CancellationToken ct) =>
        db.Set<M03UnitConversion>().AnyAsync(conversion => conversion.FromUnitCode == from && conversion.ToUnitCode == to, ct);

    private static PaymentTermWrite ReadPaymentTerm(Dictionary<string, string> row)
    {
        if (!int.TryParse(ImportValue(row, "duedays"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var dueDays))
            throw new ValidationException("Enter due days as a whole number from 0 to 3650.");
        var term = new PaymentTermWrite(ImportValue(row, "name"), dueDays, null, 0);
        ValidatePaymentTerm(term);
        return term;
    }

    private Task<bool> PaymentTermExists(string name, CancellationToken ct)
    {
        var lookup = name.ToLowerInvariant();
        return db.Set<M03PaymentTerm>().AnyAsync(term => term.Name.ToLower() == lookup, ct);
    }

    private async Task<(int Created, int Updated, int Skipped)> ImportPartyRow(
        string type, Dictionary<string, string> values, string duplicateHandling, M02User user,
        List<ImportUndoItem> undo, int created, int updated, int skipped, CancellationToken ct)
    {
        var role = type switch
        {
            "customers" => "Customer",
            "transporters" => "Transporter",
            _ => "Supplier"
        };
        var existing = await FindImportParty(values, ct);
        if (existing is not null && duplicateHandling == "skip")
            return (created, updated, skipped + 1);
        if (existing is not null)
        {
            var rolesBefore = await db.Set<M03PartyRole>().Where(x => x.PartyId == existing.PartyId)
                .Select(x => x.RoleCode).ToArrayAsync(ct);
            var before = JsonSerializer.Serialize(new ImportPartyUndo(existing, rolesBefore));
            ImportPartyValues(existing, values);
            existing.Version++;
            existing.UpdatedAt = DateTimeOffset.UtcNow;
            if (!await db.Set<M03PartyRole>().AnyAsync(x =>
                    x.PartyId == existing.PartyId && x.RoleCode == role, ct))
                db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = existing.PartyId, RoleCode = role });
            undo.Add(new ImportUndoItem("party", existing.PartyId, false, existing.Version, before));
            masters.Audit(user, "ImportUpdate", "M03Party", existing.PartyId, before, existing);
            return (created, updated + 1, skipped);
        }
        var party = new M03Party
        {
            TenantId = user.TenantId,
            PartyId = Guid.NewGuid(),
            LegalName = ImportValue(values, "legalname").Trim(),
            PartyType = "Business",
            CreditPolicy = "Warn",
            CreditStatus = "Active",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        ImportPartyValues(party, values);
        db.Add(party);
        db.Add(new M03PartyRole { TenantId = user.TenantId, PartyId = party.PartyId, RoleCode = role });
        undo.Add(new ImportUndoItem("party", party.PartyId, true, party.Version, null));
        masters.Audit(user, "ImportCreate", "M03Party", party.PartyId, null, party);
        return (created + 1, updated, skipped);
    }

    private async Task<M03Party?> FindImportParty(Dictionary<string, string> values, CancellationToken ct)
    {
        var gstin = ImportValue(values, "gstin");
        var pan = ImportValue(values, "pan").ToUpperInvariant();
        var name = ImportValue(values, "legalname").ToLowerInvariant();
        var city = ImportValue(values, "city").ToLowerInvariant();
        var matches = await db.Set<M03Party>().Where(x => x.IsActive &&
                ((!string.IsNullOrEmpty(gstin) && x.Gstin == gstin) ||
                 (!string.IsNullOrEmpty(pan) && x.Pan == pan) ||
                 (!string.IsNullOrEmpty(city) && x.City != null &&
                  x.City.ToLower() == city && x.LegalName.ToLower() == name)))
            .Take(2).ToArrayAsync(ct);
        if (matches.Length > 1)
            throw new ValidationException(AmbiguousPartyImportMessage);
        return matches.SingleOrDefault();
    }

    private const string AmbiguousPartyImportMessage =
        "This row matches more than one customer or supplier. Correct the identifying details and upload it again.";

    private static void ImportPartyValues(M03Party party, Dictionary<string, string> values)
    {
        SetIfProvided(values, "legalname", value => party.LegalName = value);
        SetIfProvided(values, "tradename", value => party.TradeName = value);
        SetIfProvided(values, "gstin", value => party.Gstin = value);
        SetIfProvided(values, "pan", value => party.Pan = MasterNormalizationPolicy.NormalizePan(value));
        SetIfProvided(values, "customercategory", value => party.CustomerCategory = value);
        SetIfProvided(values, "city", value => party.City = value);
        SetIfProvided(values, "statecode", value => party.StateCode = MasterNormalizationPolicy.NormalizeState(value));
        SetIfProvided(values, "billingaddress", value => party.BillingAddress = value);
        SetIfProvided(values, "customergroup", value => party.CustomerGroup = value);
        SetIfProvided(values, "creditpolicy", value =>
        {
            if (value is not ("Warn" or "SoftBlock" or "HardBlock"))
                throw new ValidationException("Credit policy must be Warn, SoftBlock or HardBlock.");
            party.CreditPolicy = value;
        });
        SetIfProvided(values, "creditstatus", value =>
        {
            if (value is not ("Active" or "OnHold" or "Blocked"))
                throw new ValidationException("Credit status must be Active, OnHold or Blocked.");
            party.CreditStatus = value;
        });
        SetIfProvided(values, "creditlimit", value =>
        {
            if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) || amount < 0)
                throw new ValidationException("Credit limit must be a non-negative decimal.");
            party.CreditLimit = amount;
        });
        SetIfProvided(values, "creditdays", value =>
        {
            if (!int.TryParse(value, out var days) || days < 0 || days > 3650)
                throw new ValidationException("Credit days must be between 0 and 3650.");
            party.CreditDays = days;
        });
        SetIfProvided(values, "ismsme", value => party.IsMsme = ParseBoolean(value));
        SetIfProvided(values, "udyamnumber", value => party.UdyamNumber = value);
        SetIfProvided(values, "tdscategory", value => party.TdsCategory = value);
    }

    private async Task<(int Created, int Updated, int Skipped)> ImportProductRow(
        Dictionary<string, string> values, string duplicateHandling, M02User user,
        List<ImportUndoItem> undo, int created, int updated, int skipped, CancellationToken ct)
    {
        var code = ImportValue(values, "code").Trim().ToUpperInvariant();
        if (code.Length == 0 && db.Set<M03Product>().Local.Any(product => MatchesCodeFreeProduct(product, values)))
            return (created, updated, skipped + 1);
        var matches = await MatchImportProducts(values, code).Take(2).ToArrayAsync(ct);
        if (matches.Length > 1)
            throw new ValidationException(AmbiguousProductImportMessage);
        var row = matches.SingleOrDefault();
        if (row is not null && (code.Length == 0 || duplicateHandling == "skip"))
            return (created, updated, skipped + 1);
        var attributes = ImportValue(values, "categoryattributesjson");
        if (row is not null)
        {
            var before = JsonSerializer.Serialize(row);
            ApplyProductValues(row, values, attributes);
            row.Version++;
            row.UpdatedAt = DateTimeOffset.UtcNow;
            undo.Add(new ImportUndoItem("product", row.ProductId, false, row.Version, before));
            masters.Audit(user, "ImportUpdate", "M03Product", row.ProductId, before, row);
            return (created, updated + 1, skipped);
        }
        row = new M03Product
        {
            TenantId = user.TenantId,
            ProductId = Guid.NewGuid(),
            Code = code.Length == 0 ? await AllocateProductCode(user.TenantId, ct) : code,
            Version = 1,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        ApplyProductValues(row, values, attributes);
        db.Add(row);
        undo.Add(new ImportUndoItem("product", row.ProductId, true, row.Version, null));
        masters.Audit(user, "ImportCreate", "M03Product", row.ProductId, null, row);
        return (created + 1, updated, skipped);
    }

    private static void ApplyProductValues(M03Product product, Dictionary<string, string> values, string attributes)
    {
        product.Name = ImportValue(values, "name").Trim();
        product.Category = ImportValue(values, "category").Trim();
        product.HsnCode = ImportValue(values, "hsncode").Trim();
        product.BaseUnitCode = MasterNormalizationPolicy.NormalizeUnitCode(ImportValue(values, "baseunitcode"));
        product.CategoryAttributesJson = MasterNormalizationPolicy.NormalizeProductAttributes(product.Category,
            string.IsNullOrWhiteSpace(attributes) ? "{}" : attributes);
        product.QualityReference = ImportValue(values, "qualityreferenc").Trim();
        if (values.ContainsKey("qualityreference"))
            product.QualityReference = ImportValue(values, "qualityreference").Trim();
        if (values.ContainsKey("traceable")) product.Traceable = ParseBoolean(ImportValue(values, "traceable"));
    }

    private const string AmbiguousProductImportMessage =
        "More than one product matches this row. Use an existing product code to identify the record.";

    private static string ProductImportKey(Dictionary<string, string> values)
    {
        var code = ImportValue(values, "code");
        return code.Length > 0 ? $"Code: {code}" : JsonSerializer.Serialize(new[]
        {
            ImportValue(values, "name"), ImportValue(values, "category"),
            ImportValue(values, "hsncode"), ImportValue(values, "baseunitcode")
        });
    }

    private IQueryable<M03Product> MatchImportProducts(Dictionary<string, string> values, string code)
    {
        var products = db.Set<M03Product>();
        if (code.Length > 0)
            return products.Where(product => product.Code == code);
        var name = ImportValue(values, "name").ToLowerInvariant();
        var category = ImportValue(values, "category");
        var hsn = ImportValue(values, "hsncode");
        var unit = ImportValue(values, "baseunitcode");
        return products.Where(product => product.Name.ToLower() == name && product.Category == category &&
            product.HsnCode == hsn && product.BaseUnitCode == unit);
    }

    private static bool MatchesCodeFreeProduct(M03Product product, Dictionary<string, string> values) =>
        string.Equals(product.Name, ImportValue(values, "name"), StringComparison.OrdinalIgnoreCase) &&
        product.Category == ImportValue(values, "category") && product.HsnCode == ImportValue(values, "hsncode") &&
        product.BaseUnitCode == ImportValue(values, "baseunitcode");

    private async Task<(int Created, int Updated, int Skipped)> ImportSiteRow(
        Dictionary<string, string> values, string duplicateHandling, M02User user,
        List<ImportUndoItem> undo, int created, int updated, int skipped, CancellationToken ct)
    {
        var customerId = Guid.Parse(ImportValue(values, "customerpartyid"));
        var name = ImportValue(values, "name").Trim();
        var row = await db.Set<M03Site>().SingleOrDefaultAsync(x =>
            x.CustomerPartyId == customerId && x.Name == name, ct);
        if (row is not null && duplicateHandling == "skip")
            return (created, updated, skipped + 1);
        if (row is null)
        {
            row = new M03Site
            {
                TenantId = user.TenantId,
                SiteId = Guid.NewGuid(),
                Version = 1,
                Status = "Active",
                UpdatedAt = DateTimeOffset.UtcNow
            };
            ApplySiteValues(row, values);
            db.Add(row);
            undo.Add(new ImportUndoItem("site", row.SiteId, true, row.Version, null));
            masters.Audit(user, "ImportCreate", "M03Site", row.SiteId, null, row);
            return (created + 1, updated, skipped);
        }
        var before = JsonSerializer.Serialize(row);
        ApplySiteValues(row, values);
        row.Version++;
        row.UpdatedAt = DateTimeOffset.UtcNow;
        undo.Add(new ImportUndoItem("site", row.SiteId, false, row.Version, before));
        masters.Audit(user, "ImportUpdate", "M03Site", row.SiteId, before, row);
        return (created, updated + 1, skipped);
    }

    private static void ApplySiteValues(M03Site site, Dictionary<string, string> values)
    {
        site.CustomerPartyId = Guid.Parse(ImportValue(values, "customerpartyid"));
        site.BranchId = Guid.TryParse(ImportValue(values, "branchid"), out var branchId) ? branchId : null;
        site.Name = ImportValue(values, "name").Trim();
        site.Address = ImportValue(values, "address").Trim();
        site.City = ImportValue(values, "city").Trim();
        site.StateCode = MasterNormalizationPolicy.NormalizeState(ImportValue(values, "statecode"));
        site.Gstin = string.IsNullOrWhiteSpace(ImportValue(values, "gstin"))
            ? null : MasterNormalizationPolicy.NormalizeGstin(ImportValue(values, "gstin"));
        site.Latitude = ParseNullableDecimal(ImportValue(values, "latitude"));
        site.Longitude = ParseNullableDecimal(ImportValue(values, "longitude"));
        site.AccessNotes = ImportValue(values, "accessnotes").Trim();
    }

    private static void SetIfProvided(
        Dictionary<string, string> values, string key, Action<string> set)
    {
        if (values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
            set(value.Trim());
    }

    private static bool ParseBoolean(string value) => value.Trim().ToLowerInvariant() switch
    {
        "true" or "1" or "yes" or "y" => true,
        "false" or "0" or "no" or "n" => false,
        _ => throw new ValidationException("Use true/false, yes/no or 1/0 for boolean fields.")
    };

    private static decimal? ParseNullableDecimal(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var result))
            throw new ValidationException("Enter a numeric value using invariant decimal notation.");
        return result;
    }
}
