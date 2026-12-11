using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Masters;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    private static bool IsLinkedMasterImport(string type) => type is "contacts" or "plants";

    private async Task<Guid> ResolveImportParty(string reference, bool supplierOnly, CancellationToken ct)
    {
        if (reference.Length == 0)
            throw new ValidationException(supplierOnly ? "Enter a supplier name or GSTIN." : "Enter a party name or GSTIN.");
        var name = reference.ToLowerInvariant();
        var gstin = reference.ToUpperInvariant();
        var parties = db.Set<M03Party>().Where(party => party.IsActive &&
            (party.Gstin == gstin || party.LegalName.ToLower() == name ||
             (party.TradeName != null && party.TradeName.ToLower() == name)));
        if (supplierOnly)
            parties = parties.Where(party => db.Set<M03PartyRole>().Any(role =>
                role.PartyId == party.PartyId && role.RoleCode == "Supplier"));
        var matches = await parties.Select(party => party.PartyId).Take(2).ToArrayAsync(ct);
        return matches.Length switch
        {
            1 => matches[0],
            0 => throw new ValidationException("No active party matches. Check the name or GSTIN and the required role."),
            _ => throw new ValidationException("More than one party matches. Use a unique name or GSTIN.")
        };
    }

    private async Task<ContactWrite> ReadContactImport(Dictionary<string, string> row, CancellationToken ct)
    {
        var partyId = await ResolveImportParty(ImportValue(row, "party"), false, ct);
        Guid? siteId = null;
        var site = ImportValue(row, "site").ToLowerInvariant();
        if (site.Length > 0)
        {
            var matches = await db.Set<M03Site>().Where(item => item.CustomerPartyId == partyId &&
                item.Status == "Active" && item.Name.ToLower() == site).Select(item => item.SiteId).Take(2).ToArrayAsync(ct);
            if (matches.Length != 1)
                throw new ValidationException("Enter the unique name of an active site belonging to this party.");
            siteId = matches[0];
        }
        var request = new ContactWrite(partyId, siteId, ImportValue(row, "name"), ImportValue(row, "role"),
            MasterNormalizationPolicy.Clean(ImportValue(row, "email")),
            MasterNormalizationPolicy.NormalizeMobile(ImportValue(row, "mobile")), false, false, false, null, 0);
        await ValidateNewContact(request, ct);
        return request;
    }

    private async Task<PlantWrite> ReadPlantImport(Dictionary<string, string> row, CancellationToken ct)
    {
        var supplierId = await ResolveImportParty(ImportValue(row, "supplier"), true, ct);
        Guid? branchId = null;
        var branch = ImportValue(row, "branch");
        if (branch.Length > 0)
        {
            var branches = OnboardingStore.Decode(await onboarding.Current()).Branches;
            var matches = branches.Where(item => string.Equals(item.Name, branch, StringComparison.OrdinalIgnoreCase))
                .Take(2).ToArray();
            if (matches.Length != 1)
                throw new ValidationException("Enter the unique branch name shown in Company Setup.");
            branchId = matches[0].Id;
        }
        var capacity = ParseNullableDecimal(ImportValue(row, "capacityperhour"));
        if (capacity is { } value && (value >= 1_000_000_000_000_000m || decimal.Round(value, 3) != value))
            throw new ValidationException("Plant capacity must fit 15 whole and three decimal digits.");
        var grades = ImportValue(row, "grades").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var request = new PlantWrite(supplierId, branchId, ImportValue(row, "name"), ImportValue(row, "address"),
            ImportValue(row, "city"), ImportValue(row, "statecode"), capacity, grades);
        await ValidateNewPlant(request, ct);
        return request;
    }

    private Task<bool> ContactImportExists(ContactWrite request, CancellationToken ct)
    {
        var name = request.Name.ToLowerInvariant();
        var role = request.Role.ToLowerInvariant();
        var email = (request.Email ?? "").ToLowerInvariant();
        return db.Set<M03Contact>().AnyAsync(item => item.PartyId == request.PartyId && item.SiteId == request.SiteId &&
            item.Name.ToLower() == name && item.Role.ToLower() == role &&
            (item.Email ?? "").ToLower() == email && item.Mobile == request.Mobile, ct);
    }

    private Task<bool> PlantImportExists(PlantWrite request, CancellationToken ct)
    {
        var name = request.Name.ToLowerInvariant();
        return db.Set<M03Plant>().AnyAsync(item => item.SupplierPartyId == request.SupplierPartyId &&
            item.Name.ToLower() == name, ct);
    }

    private async Task<(string Key, bool Exists)> PreviewLinkedMaster(string type, Dictionary<string, string> row,
        CancellationToken ct)
    {
        if (type == "contacts")
        {
            var contact = await ReadContactImport(row, ct);
            RecordOrVerifyImportLinks(row, contact.PartyId, contact.SiteId);
            var key = JsonSerializer.Serialize(new { contact.PartyId, contact.SiteId,
                Name = contact.Name.ToLowerInvariant(), Role = contact.Role.ToLowerInvariant(),
                Email = (contact.Email ?? "").ToLowerInvariant(), Mobile = contact.Mobile ?? "" });
            return (key, await ContactImportExists(contact, ct));
        }
        var plant = await ReadPlantImport(row, ct);
        RecordOrVerifyImportLinks(row, plant.SupplierPartyId, plant.BranchId);
        var plantKey = JsonSerializer.Serialize(new { plant.SupplierPartyId, Name = plant.Name.ToLowerInvariant() });
        return (plantKey, await PlantImportExists(plant, ct));
    }

    private static void RecordOrVerifyImportLinks(Dictionary<string, string> row, Guid party, Guid? location)
    {
        var link = $"{party:D}/{location:D}";
        if (row.TryGetValue("resolvedlinks", out var previous) && previous != link)
            throw new ValidationException("A linked record changed after preview. Preview the workbook again.");
        row["resolvedlinks"] = link;
    }

    private async Task<ImportUndoItem?> StageLinkedMasterImport(M02User user, string type, Dictionary<string, string> row,
        CancellationToken ct)
    {
        if (type == "contacts")
        {
            var contact = await ReadContactImport(row, ct);
            RecordOrVerifyImportLinks(row, contact.PartyId, contact.SiteId);
            if (await ContactImportExists(contact, ct)) return null;
            var created = AddContact(user, contact, "ImportCreate");
            return new ImportUndoItem("contact", created.ContactId, true, created.Version, null);
        }
        var plant = await ReadPlantImport(row, ct);
        RecordOrVerifyImportLinks(row, plant.SupplierPartyId, plant.BranchId);
        if (await PlantImportExists(plant, ct)) return null;
        var added = AddPlant(user, plant, "ImportCreate");
        return new ImportUndoItem("plant", added.PlantId, true, added.Version, null);
    }
}
