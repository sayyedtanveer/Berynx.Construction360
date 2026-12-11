using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Berynx.Application.Masters.Queries;
using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;
using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Berynx.Infrastructure.Masters;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Api.Procurement;

internal static class SupplierOfferWorkbookEndpoints
{
    private const int MaximumRows = 250;
    private const string WorkbookConfirmed = "Supplier workbook confirmed";
    private static readonly string[] Headers = ["supplier", "productCode", "plant", "purchaseUnit", "rate",
        "effectiveFrom", "effectiveTo", "minimumQuantity", "leadTimeDays", "paymentTerms", "freight", "discount",
        "loading", "unloading", "pumping", "otherCharges", "tax", "recoverableTax", "serviceArea", "availability",
        "preferred", "active", "rowReference"];

    private sealed record RowReference(Guid TenantId, Guid BranchId, Guid OfferId, long Version);
    private sealed record ImportCounts(int Created, int Updated)
    {
        public int RowCount => Created + Updated;
    }
    private sealed record ImportRow(int RowNumber, Guid? OfferId, SupplierOfferWrite Offer,
        string Supplier, string ProductCode, string Plant);

    internal static void MapSupplierOfferWorkbook(this RouteGroupBuilder api)
    {
        api.MapGet("/supplier-offers/workbook", Download);
        api.MapGet("/supplier-offers/import/history", History);
        api.MapPost("/supplier-offers/import/preview", (Guid branchId, IFormFile file, BerynxDbContext db,
            ITenantModuleAccess access, ICurrentTenantContext tenant, IDataProtectionProvider protection, CancellationToken ct) =>
            Import(branchId, file, null, db, access, tenant, protection, ct)).DisableAntiforgery();
        api.MapPost("/supplier-offers/import/confirm", (Guid branchId, IFormFile file, string previewToken,
            BerynxDbContext db, ITenantModuleAccess access, ICurrentTenantContext tenant, IDataProtectionProvider protection,
            CancellationToken ct) => Import(branchId, file, previewToken, db, access, tenant, protection, ct)).DisableAntiforgery();
    }

    private static async Task<IResult> History(Guid branchId, BerynxDbContext db, ITenantModuleAccess access, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        if (!await SupplierOfferEndpoints.Allowed(access, actor.UserId, branchId, false, ct)) return Results.Forbid();
        var audits = await db.Set<M07Activity>().AsNoTracking()
            .Where(x => x.EntityType == "SupplierOffer" && x.Action == WorkbookConfirmed && x.EntityId == branchId)
            .OrderByDescending(x => x.At).ThenByDescending(x => x.ActivityId)
            .Select(x => new { x.ActivityId, x.DetailJson, x.At }).Take(50).ToArrayAsync(ct);
        return Results.Ok(audits.Select(x =>
        {
            var counts = JsonSerializer.Deserialize<ImportCounts>(x.DetailJson)!;
            return new { batchId = x.ActivityId, counts.Created, counts.Updated, counts.RowCount, confirmedAt = x.At };
        }));
    }

    private static async Task<IResult> Download(Guid branchId, bool? includeExisting, BerynxDbContext db,
        ITenantModuleAccess access, ICurrentTenantContext tenant, IDataProtectionProvider protection, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        if (!await SupplierOfferEndpoints.Allowed(access, actor.UserId, branchId, includeExisting != true, ct))
            return Results.Forbid();

        var rows = new List<string[]>();
        if (includeExisting == true)
        {
            var offers = await (from offer in db.Set<M07SupplierOffer>().AsNoTracking()
                join supplier in db.Set<M03Party>() on new { offer.TenantId, PartyId = offer.SupplierPartyId }
                    equals new { supplier.TenantId, supplier.PartyId }
                join product in db.Set<M03Product>() on new { offer.TenantId, offer.ProductId }
                    equals new { product.TenantId, product.ProductId }
                where offer.BranchId == branchId
                orderby supplier.LegalName, product.Code, offer.EffectiveFrom, offer.OfferId
                select new { offer, supplier.LegalName, supplier.Gstin, product.Code })
                .Take(MaximumRows + 1).ToArrayAsync(ct);
            if (offers.Length > MaximumRows)
                return Results.Conflict(new { detail = "This branch exceeds the 250-row edit workbook limit." });
            var plantIds = offers.Where(row => row.offer.PlantId.HasValue).Select(row => row.offer.PlantId!.Value).ToArray();
            var plants = await db.Set<M03Plant>().AsNoTracking().Where(plant => plantIds.Contains(plant.PlantId))
                .ToDictionaryAsync(plant => plant.PlantId, plant => plant.Name, ct);
            var references = protection.CreateProtector("M07.SupplierOfferWorkbook.Row.v1");
            foreach (var row in offers)
            {
                var o = row.offer;
                string Format(decimal? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "";
                rows.Add([row.Gstin ?? row.LegalName, row.Code,
                    o.PlantId is { } plantId ? plants.GetValueOrDefault(plantId, "") : "", o.PurchaseUnitCode, Format(o.Rate),
                    o.EffectiveFrom.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    o.EffectiveTo?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "", Format(o.MinimumQuantity),
                    o.LeadTimeDays?.ToString(CultureInfo.InvariantCulture) ?? "", o.PaymentTerms, Format(o.Freight), Format(o.Discount),
                    Format(o.Loading), Format(o.Unloading), Format(o.Pumping), Format(o.OtherCharges), Format(o.Tax),
                    Format(o.RecoverableTax), o.ServiceArea, o.Availability, o.Preferred ? "true" : "false",
                    o.Active ? "true" : "false",
                    references.Protect(JsonSerializer.Serialize(new RowReference(tenant.TenantId, branchId, o.OfferId, o.Version)))]);
            }
        }

        return Results.File(MasterImportTemplateWorkbook.Create(Headers,
            [["Enter supplier GSTIN or exact legal name, exact product code and optional plant name."],
             ["Use yyyy-MM-dd dates; enter 0 for confirmed zero charges and leave unknown amounts blank."],
             ["Use Unknown, Confirmed or Unavailable for availability; use true or false for flags."],
             ["Leave RowReference blank on new offers. Keep exported references unchanged for edits."],
             ["Delete rows you do not intend to update. Preview before confirming."]],
            rows), MasterImportTemplateWorkbook.ContentType, includeExisting == true ? "supplier-offer-edits.xlsx" : "supplier-offer-template.xlsx");
    }

    private static async Task<IResult> Import(Guid branchId, IFormFile file, string? previewToken, BerynxDbContext db,
        ITenantModuleAccess access, ICurrentTenantContext tenant, IDataProtectionProvider protection, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        if (!await SupplierOfferEndpoints.Allowed(access, actor.UserId, branchId, true, ct)) return Results.Forbid();
        if (file.Length is <= 0 or > 5_000_000 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            return Results.BadRequest(new { detail = "Upload an Excel .xlsx file of up to 5 MB." });

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await using var input = file.OpenReadStream();
        (int RowNumber, Dictionary<string, string> Values)[] source;
        try { source = await EfMastersWriteStore.ReadSupplierOfferWorkbook(input, ct); }
        catch (Exception error) when (error is InvalidDataException or ArgumentException or System.Xml.XmlException)
        {
            return Results.BadRequest(new { detail = "The workbook could not be read. Use the supplier offer template." });
        }
        if (source.Length is 0 or > MaximumRows)
            return Results.BadRequest(new { detail = "Upload one to 250 non-empty offer rows." });

        var references = protection.CreateProtector("M07.SupplierOfferWorkbook.Row.v1");
        var previews = protection.CreateProtector("M07.SupplierOfferWorkbook.Preview.v1").ToTimeLimitedDataProtector();
        var errors = new List<object>();
        var pending = new List<ImportRow>();
        var targets = new HashSet<Guid>();
        var newKeys = new HashSet<(Guid, Guid, Guid?, string, DateOnly)>();
        foreach (var (rowNumber, row) in source)
        {
            try
            {
                string Get(string key) => row.GetValueOrDefault(key, "").Trim();
                var supplierText = Get("supplier");
                var productCode = Get("productcode");
                var plantName = Get("plant");
                var unit = Get("purchaseunit").ToUpperInvariant();
                var supplier = await db.Set<M03Party>().AsNoTracking().Where(x => x.IsActive &&
                    (x.Gstin == supplierText || x.LegalName == supplierText) &&
                    db.Set<M03PartyRole>().Any(role => role.PartyId == x.PartyId && role.RoleCode == "Supplier"))
                    .Select(x => x.PartyId).Take(2).ToArrayAsync(ct);
                var product = await db.Set<M03Product>().AsNoTracking().Where(x => x.IsActive && x.Code == productCode)
                    .Select(x => x.ProductId).Take(2).ToArrayAsync(ct);
                if (supplier.Length != 1 || product.Length != 1)
                    throw new ValidationException("Use an unambiguous active supplier GSTIN or legal name and active product code.");

                Guid? plantId = null;
                if (plantName.Length > 0)
                {
                    var plants = await db.Set<M03Plant>().AsNoTracking().Where(x => x.IsActive && x.Name == plantName &&
                        x.SupplierPartyId == supplier[0] && (x.BranchId == null || x.BranchId == branchId))
                        .Select(x => x.PlantId).Take(2).ToArrayAsync(ct);
                    if (plants.Length != 1) throw new ValidationException("Use an unambiguous active plant for this supplier and branch.");
                    plantId = plants[0];
                }

                var referenceText = Get("rowreference");
                var reference = referenceText.Length == 0 ? null
                    : JsonSerializer.Deserialize<RowReference>(references.Unprotect(referenceText));
                if (reference is not null && (reference.TenantId != tenant.TenantId || reference.BranchId != branchId || !targets.Add(reference.OfferId)))
                    throw new ValidationException("The edit reference is duplicated or belongs to a different workspace or branch.");

                var date = Date(Get("effectivefrom")) ?? throw new ValidationException("Effective from is required.");
                if (reference is not null && !await db.Set<M07SupplierOffer>().AnyAsync(x => x.BranchId == branchId &&
                    x.OfferId == reference.OfferId && x.Version == reference.Version && x.SupplierPartyId == supplier[0] &&
                    x.ProductId == product[0] && x.PlantId == plantId && x.PurchaseUnitCode == unit && x.EffectiveFrom == date, ct))
                    throw new ValidationException("Keep the exported supplier, product, plant, unit and start date. Export again if the offer changed.");
                if (reference is null && (!newKeys.Add((supplier[0], product[0], plantId, unit, date)) ||
                    await db.Set<M07SupplierOffer>().AnyAsync(x => x.BranchId == branchId && x.SupplierPartyId == supplier[0] &&
                        x.ProductId == product[0] && x.PlantId == plantId && x.PurchaseUnitCode == unit && x.EffectiveFrom == date, ct)))
                    throw new ValidationException("An offer already uses this supplier, product, plant, unit and start date. Export it to edit.");

                var offer = new SupplierOfferWrite(branchId, supplier[0], product[0], plantId, unit,
                    Number(Get("rate")) ?? throw new ValidationException("Rate is required."), date, Date(Get("effectiveto")),
                    Number(Get("minimumquantity")) ?? 0, Integer(Get("leadtimedays")), Get("paymentterms"),
                    Number(Get("freight")), Flag(Get("preferred"), false), Flag(Get("active"), true), reference?.Version ?? 0,
                    Number(Get("discount")), Number(Get("loading")), Number(Get("unloading")), Number(Get("pumping")),
                    Number(Get("othercharges")), Number(Get("tax")), Number(Get("recoverabletax")), Get("servicearea"),
                    Get("availability") is { Length: > 0 } availability ? availability : "Unknown");

                var result = await SupplierOfferEndpoints.Save(reference?.OfferId, offer, db, access, tenant, ct, validateOnly: true);
                if (result is not IStatusCodeHttpResult { StatusCode: 204 })
                    throw new ValidationException("Offer is out of scope or changed since export. Export again.");
                pending.Add(new(rowNumber, reference?.OfferId, offer, supplierText, productCode, plantName));
            }
            catch (ValidationException error) { errors.Add(new { rowNumber, message = error.Message }); }
            catch (Exception error) when (error is CryptographicException or JsonException)
            {
                errors.Add(new { rowNumber, message = "Invalid row reference. Export the offer again." });
            }
        }
        if (errors.Count > 0) return Results.BadRequest(new { errors });

        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            tenant = tenant.TenantId, actor = actor.UserId, branchId, pending
        })));
        if (previewToken is null)
            return Results.Ok(new
            {
                rows = pending.Count,
                previewToken = previews.Protect(fingerprint, TimeSpan.FromMinutes(15)),
                changes = pending.Select(row => new { row.RowNumber, action = row.OfferId.HasValue ? "Update" : "Create",
                    row.Supplier, row.ProductCode, row.Plant, row.Offer.PurchaseUnitCode, row.Offer.Rate, row.Offer.EffectiveFrom })
            });

        try
        {
            if (previews.Unprotect(previewToken) != fingerprint)
                return Results.Conflict(new { detail = "The workbook or resolved records changed after preview. Preview again." });
        }
        catch (CryptographicException)
        {
            return Results.Conflict(new { detail = "The preview is invalid or expired. Preview the workbook again." });
        }

        foreach (var row in pending)
        {
            var result = await SupplierOfferEndpoints.Save(row.OfferId, row.Offer, db, access, tenant, ct);
            if (result is not IStatusCodeHttpResult { StatusCode: 200 }) return result;
        }
        var counts = new ImportCounts(pending.Count(x => x.OfferId is null), pending.Count(x => x.OfferId.HasValue));
        var batchId = Guid.NewGuid();
        db.Add(new M07Activity
        {
            TenantId = tenant.TenantId, ActivityId = batchId, ActorUserId = actor.UserId,
            EntityType = "SupplierOffer", EntityId = branchId, Action = WorkbookConfirmed,
            DetailJson = JsonSerializer.Serialize(counts), At = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return Results.Ok(new { batchId, counts.Created, counts.Updated, counts.RowCount });
    }

    private static decimal? Number(string value) => value.Length == 0 ? null
        : decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
            ? number : throw new ValidationException("Enter decimal amounts with a decimal point.");

    private static int? Integer(string value) => value.Length == 0 ? null
        : int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number : throw new ValidationException("Lead time must be whole days.");

    private static DateOnly? Date(string value) => value.Length == 0 ? null
        : DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ValidationException("Enter dates as yyyy-MM-dd text.");

    private static bool Flag(string value, bool fallback) => value.ToLowerInvariant() switch
    {
        "" => fallback,
        "true" or "1" => true,
        "false" or "0" => false,
        _ => throw new ValidationException("Enter true or false for Preferred and Active.")
    };
}
