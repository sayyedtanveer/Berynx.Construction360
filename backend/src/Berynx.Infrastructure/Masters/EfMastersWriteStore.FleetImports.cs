using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Berynx.Application.Masters;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    private static bool IsFleetImport(string type) => type is "equipment" or "vehicles" or "drivers" or "transporters";

    private static Dictionary<string, string> FleetFields(string type, Dictionary<string, string> row)
    {
        string[] fields = type switch
        {
            "equipment" => ["name", "equipmenttype", "pumptype", "capacity", "capacityunitcode", "owner", "insuranceexpireson", "fitnessexpireson"],
            "vehicles" => ["registrationnumber", "type", "capacity", "capacityunitcode", "ownership", "transporter", "insuranceexpireson", "pucexpireson", "fitnessexpireson"],
            "drivers" => ["name", "mobile", "licencenumber", "licenceexpireson", "vehicleregistration"],
            "transporters" => ["legalname", "tradename", "gstin", "pan", "city", "statecode", "billingaddress"],
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };
        return row.Where(field => fields.Contains(field.Key)).ToDictionary();
    }

    private async Task<(string Key, bool Exists)> PreviewFleetImport(string type, Dictionary<string, string> row,
        CancellationToken ct)
    {
        if (row.Values.Any(value => value.Contains('\0')))
            throw new ValidationException("Remove unsupported characters before importing this row.");
        switch (type)
        {
            case "equipment":
                return await PreviewEquipmentImport(row, ct);
            case "vehicles":
                var vehicle = await ReadVehicleImport(row, ct);
                return (vehicle.RegistrationNumber, await VehicleRegistrationExists(vehicle.RegistrationNumber, ct));
            case "drivers":
                var driver = await ReadDriverImport(row, ct);
                return (driver.LicenceNumber, await DriverLicenceExists(driver.LicenceNumber, ct));
            case "transporters":
                await ValidateTransporterImport(row, ct);
                var taxId = ImportValue(row, "gstin");
                if (taxId.Length == 0) taxId = ImportValue(row, "pan");
                var existingParty = await FindImportParty(row, ct);
                if (existingParty is not null && !await db.Set<M03PartyRole>().AnyAsync(role =>
                        role.PartyId == existingParty.PartyId && role.RoleCode == "Transporter", ct))
                    throw new ValidationException("An existing party matches this row. Add the Transporter role to that party before importing vehicles.");
                return (taxId.Length > 0 ? taxId : JsonSerializer.Serialize(new[] {
                    ImportValue(row, "city"), ImportValue(row, "legalname")
                }), existingParty is not null);
            default:
                throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    private async Task<ImportUndoItem?> StageFleetImport(M02User user, string type, Dictionary<string, string> row,
        CancellationToken ct)
    {
        switch (type)
        {
            case "equipment":
                return await StageEquipmentImport(user, row, ct);
            case "vehicles":
                var vehicle = await ReadVehicleImport(row, ct);
                if (await VehicleRegistrationExists(vehicle.RegistrationNumber, ct)) return null;
                var addedVehicle = AddVehicle(user, vehicle, vehicle.RegistrationNumber, "ImportCreate");
                return new ImportUndoItem("vehicle", addedVehicle.VehicleId, true, addedVehicle.Version, null);
            case "drivers":
                var driver = await ReadDriverImport(row, ct);
                if (await DriverLicenceExists(driver.LicenceNumber, ct)) return null;
                var addedDriver = AddDriver(user, driver, driver.Mobile, "ImportCreate");
                return new ImportUndoItem("driver", addedDriver.DriverId, true, addedDriver.Version, null);
            case "transporters":
                var (_, exists) = await PreviewFleetImport(type, row, ct);
                if (exists) return null;
                if (StagedTransporterExists(row)) return null;
                var undo = new List<ImportUndoItem>();
                await ImportPartyRow(type, row, "skip", user, undo, 0, 0, 0, ct);
                return undo.SingleOrDefault();
            default:
                throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    private async Task ValidateTransporterImport(Dictionary<string, string> row, CancellationToken ct)
    {
        await ValidateImportRow("suppliers", row, ct);
        if (ImportValue(row, "city").Length == 0 && ImportValue(row, "gstin").Length == 0 && ImportValue(row, "pan").Length == 0)
            throw new ValidationException("Enter the transporter city, GSTIN or PAN so duplicates can be checked.");
        if (ImportValue(row, "tradename").Length > 200 || ImportValue(row, "city").Length > 100)
            throw new ValidationException("Enter a trade name of up to 200 characters and a city of up to 100 characters.");
    }

    private bool StagedTransporterExists(Dictionary<string, string> row)
    {
        var gstin = ImportValue(row, "gstin");
        var pan = ImportValue(row, "pan");
        var name = ImportValue(row, "legalname");
        var city = ImportValue(row, "city");
        return db.Set<M03Party>().Local.Any(party => party.IsActive &&
            ((gstin.Length > 0 && string.Equals(gstin, party.Gstin, StringComparison.OrdinalIgnoreCase)) ||
             (pan.Length > 0 && string.Equals(pan, party.Pan, StringComparison.OrdinalIgnoreCase)) ||
             (city.Length > 0 && string.Equals(city, party.City, StringComparison.OrdinalIgnoreCase) &&
              string.Equals(name, party.LegalName, StringComparison.OrdinalIgnoreCase))));
    }

    private async Task<VehicleWrite> ReadVehicleImport(Dictionary<string, string> row, CancellationToken ct)
    {
        var transporter = ImportValue(row, "transporter");
        Guid? transporterId = transporter.Length == 0 ? null : await ResolveImportParty(transporter, false, ct);
        if (transporterId is { } partyId && !await db.Set<M03PartyRole>().AnyAsync(role =>
                role.PartyId == partyId && role.RoleCode == "Transporter", ct))
            throw new ValidationException("Select an active party with the Transporter role.");
        VerifyFleetLink(row, transporterId);
        var registration = MasterNormalizationPolicy.NormalizeRegistration(ImportValue(row, "registrationnumber"));
        var capacity = ParseNullableDecimal(ImportValue(row, "capacity"))
            ?? throw new ValidationException("Enter a positive vehicle capacity.");
        var request = new VehicleWrite(registration, ImportValue(row, "type"), capacity,
            MasterNormalizationPolicy.NormalizeUnitCode(ImportValue(row, "capacityunitcode")),
            ImportValue(row, "ownership"), transporterId, ReadFleetDate(row, "insuranceexpireson"),
            ReadFleetDate(row, "pucexpireson"), ReadFleetDate(row, "fitnessexpireson"), 0);
        if (request.Type.Length > 32 || capacity >= 1_000_000_000_000_000m || decimal.Round(capacity, 3) != capacity)
            throw new ValidationException("Use a vehicle type of up to 32 characters and capacity with up to three decimal places.");
        await ValidateNewVehicle(request, ct);
        return request;
    }

    private async Task<DriverWrite> ReadDriverImport(Dictionary<string, string> row, CancellationToken ct)
    {
        var registration = ImportValue(row, "vehicleregistration");
        Guid? vehicleId = null;
        if (registration.Length > 0)
        {
            registration = MasterNormalizationPolicy.NormalizeRegistration(registration);
            vehicleId = await db.Set<M03Vehicle>().Where(item => item.IsActive && item.RegistrationNumber == registration)
                .Select(item => (Guid?)item.VehicleId).SingleOrDefaultAsync(ct)
                ?? throw new ValidationException("Select an active vehicle registration.");
        }
        VerifyFleetLink(row, vehicleId);
        var expiry = ReadFleetDate(row, "licenceexpireson")
            ?? throw new ValidationException("Enter the driver licence expiry date.");
        var request = new DriverWrite(ImportValue(row, "name"), ImportValue(row, "mobile"),
            ImportValue(row, "licencenumber").ToUpperInvariant(), expiry, vehicleId, 0);
        if (request.Name.Length > 150 || request.LicenceNumber.Length > 40)
            throw new ValidationException("Use a driver name of up to 150 characters and a licence number of up to 40 characters.");
        return request with { Mobile = await ValidateNewDriver(request, ct) };
    }

    private static void VerifyFleetLink(Dictionary<string, string> row, Guid? link)
    {
        var value = link?.ToString("D") ?? "";
        if (row.TryGetValue("resolvedlink", out var previous) && previous != value)
            throw new ValidationException("A linked record changed after preview. Preview the workbook again.");
        row["resolvedlink"] = value;
    }

    private Task<bool> VehicleRegistrationExists(string registration, CancellationToken ct) =>
        db.Set<M03Vehicle>().AnyAsync(item => item.RegistrationNumber == registration, ct);

    private Task<bool> DriverLicenceExists(string licence, CancellationToken ct) =>
        db.Set<M03Driver>().AnyAsync(item => item.LicenceNumber == licence, ct);

    private static DateOnly? ReadFleetDate(Dictionary<string, string> row, string field)
    {
        var value = ImportValue(row, field);
        if (value.Length == 0) return null;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw new ValidationException("Enter expiry dates as text using YYYY-MM-DD.");
    }

    private async Task<EquipmentWrite> ReadEquipmentImport(Dictionary<string, string> row, CancellationToken ct)
    {
        var owner = ImportValue(row, "owner");
        Guid? ownerId = owner.Length == 0 ? null : await ResolveImportParty(owner, false, ct);
        VerifyFleetLink(row, ownerId);
        var unit = MasterNormalizationPolicy.Clean(ImportValue(row, "capacityunitcode"));
        var request = new EquipmentWrite(ImportValue(row, "name"), ImportValue(row, "equipmenttype"),
            ImportValue(row, "pumptype"), ParseNullableDecimal(ImportValue(row, "capacity")),
            unit is null ? null : MasterNormalizationPolicy.NormalizeUnitCode(unit), ownerId,
            ReadFleetDate(row, "insuranceexpireson"), ReadFleetDate(row, "fitnessexpireson"), 0);
        await ValidateEquipment(request, ct);
        return request;
    }

    private Task<bool> EquipmentImportExists(EquipmentWrite request, CancellationToken ct)
    {
        var name = request.Name.ToLowerInvariant();
        var type = request.EquipmentType.ToLowerInvariant();
        return db.Set<M03Equipment>().AnyAsync(item => item.Name.ToLower() == name &&
            item.EquipmentType.ToLower() == type, ct);
    }

    private async Task<(string Key, bool Exists)> PreviewEquipmentImport(Dictionary<string, string> row,
        CancellationToken ct)
    {
        var request = await ReadEquipmentImport(row, ct);
        return (JsonSerializer.Serialize(new[] { request.EquipmentType.ToLowerInvariant(), request.Name.ToLowerInvariant() }),
            await EquipmentImportExists(request, ct));
    }

    private async Task<ImportUndoItem?> StageEquipmentImport(M02User user, Dictionary<string, string> row,
        CancellationToken ct)
    {
        var request = await ReadEquipmentImport(row, ct);
        if (await EquipmentImportExists(request, ct)) return null;
        var item = AddEquipment(user, request, "ImportCreate");
        return new ImportUndoItem("equipment", item.EquipmentId, true, item.Version, null);
    }
}
