using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Api.Procurement;

internal static class SupplierOfferEndpoints
{
    internal const string ViewSourcing = "m07.supplier_sourcing.view";
    internal const string ViewComparison = "m07.supplier_comparison.view";
    internal const string ManageSourcing = "m07.supplier_sourcing.manage";
    internal static void MapSupplierOffers(this RouteGroupBuilder api)
    {
        api.MapGet("/supplier-offers/branches", async (bool? comparison, BerynxDbContext db, ITenantModuleAccess access, CancellationToken ct) =>
        {
            var actor = (await access.CurrentUser(ct)).UserId;
            var permission = comparison == true ? ViewComparison : ViewSourcing;
            await access.Require("M07", permission, ct);
            var company = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
            var setup = JsonSerializer.Deserialize<Setup>(company.Configuration, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new Setup();
            var branches = new List<object>();
            foreach (var branch in setup.Branches.OrderBy(branch => branch.Name))
                if (await Allowed(access, actor, branch.Id, permission, false, ct))
                    branches.Add(new { branch.Id, branch.Name });
            return Results.Ok(new { branches });
        });
        api.MapSupplierOfferWorkbook();
        api.MapGet("/supplier-offers", List);
        api.MapGet("/supplier-offers/purchase-history", async (Guid branchId, Guid supplierPartyId, Guid productId,
            BerynxDbContext db, ITenantModuleAccess access, CancellationToken ct) =>
            await Allowed(access, (await access.CurrentUser(ct)).UserId, branchId, false, ct)
                ? Results.Ok(await SupplierOfferUnits.PurchaseHistory(db, branchId, supplierPartyId, productId, ct))
                : Results.Forbid());
        api.MapPost("/supplier-offers", (SupplierOfferWrite request, BerynxDbContext db, ITenantModuleAccess access,
            ICurrentTenantContext tenant, CancellationToken ct) => Save(null, request, db, access, tenant, ct));
        api.MapPut("/supplier-offers/{offerId:guid}", (Guid offerId, SupplierOfferWrite request, BerynxDbContext db,
            ITenantModuleAccess access, ICurrentTenantContext tenant, CancellationToken ct) => Save(offerId, request, db, access, tenant, ct));
    }

    private static async Task<IResult> List(Guid branchId, Guid? productId, Guid? supplierPartyId, decimal? quantity,
        DateOnly? deliveryDate, Guid? siteId, Guid? salesOrderLineId, bool? comparison, BerynxDbContext db, ITenantModuleAccess access, CancellationToken ct)
    {
        if (quantity is <= 0 or >= 1_000_000_000_000_000m)
            return Results.BadRequest(new { detail = "Enter a positive purchase quantity within the supported range." });
        var actor = (await access.CurrentUser(ct)).UserId;
        var permission = comparison == true || quantity.HasValue || siteId.HasValue || salesOrderLineId.HasValue
            ? ViewComparison : ViewSourcing;
        if (!await Allowed(access, actor, branchId, permission, false, ct)) return Results.Forbid();
        var site = siteId.HasValue ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.SiteId == siteId && x.Status == "Active" && (x.BranchId == null || x.BranchId == branchId), ct) : null;
        if (siteId.HasValue && site is null) return Results.NotFound();
        decimal? salesValue = null;
        if (salesOrderLineId.HasValue)
        {
            var source = await (from line in db.Set<M06SalesOrderLine>().AsNoTracking()
                join order in db.Set<M06SalesOrder>().AsNoTracking() on new { line.TenantId, line.SalesOrderId }
                    equals new { order.TenantId, order.SalesOrderId }
                where line.LineId == salesOrderLineId && line.ProductId == productId && order.BranchId == branchId
                select new { line.OrderedQuantity, line.TaxableAmount, order.SalesOwnerUserId, order.SiteId }).SingleOrDefaultAsync(ct);
            if (source is null || !await access.CanAccess("M06", actor, "m06.orders.view", branchId, null,
                    source.SalesOwnerUserId, ct, write: false)) return Results.NotFound();
            if (!siteId.HasValue && source.SiteId is { } orderSite)
                site = await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x => x.SiteId == orderSite &&
                    x.Status == "Active" && (x.BranchId == null || x.BranchId == branchId), ct);
            if (source.SiteId == site?.SiteId && quantity is { } q && q <= source.OrderedQuantity && source.OrderedQuantity > 0)
                salesValue = decimal.Round(source.TaxableAmount * (q / source.OrderedQuantity), 2, MidpointRounding.AwayFromZero);
        }
        var canEdit = await Allowed(access, actor, branchId, true, ct);
        var date = deliveryDate ?? DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var rows = await (from offer in db.Set<M07SupplierOffer>().AsNoTracking()
            join product in db.Set<M03Product>() on new { offer.TenantId, offer.ProductId } equals new { product.TenantId, product.ProductId }
            join supplier in db.Set<M03Party>() on new { offer.TenantId, Id = offer.SupplierPartyId } equals new { supplier.TenantId, Id = supplier.PartyId }
            where offer.BranchId == branchId && (!productId.HasValue || offer.ProductId == productId)
                && (!supplierPartyId.HasValue || offer.SupplierPartyId == supplierPartyId)
            orderby offer.Preferred descending, supplier.LegalName, product.Name, offer.OfferId
            select new { offer, product, supplier, supplierRole = db.Set<M03PartyRole>().Any(role =>
                role.TenantId == offer.TenantId && role.PartyId == offer.SupplierPartyId && role.RoleCode == "Supplier") }).Take(500).ToListAsync(ct);
        var plantIds = rows.Where(x => x.offer.PlantId.HasValue).Select(x => x.offer.PlantId!.Value).Distinct().ToArray();
        var plants = await db.Set<M03Plant>().AsNoTracking().Where(x => plantIds.Contains(x.PlantId)).ToDictionaryAsync(x => x.PlantId, ct);
        var conversions = await SupplierOfferUnits.Read(db, rows.SelectMany(x => new[] {
            x.offer.PurchaseUnitCode, x.product.BaseUnitCode }).Distinct().ToArray(), ct);
        return Results.Ok(rows.Select(row =>
        {
            var o = row.offer;
            var plant = o.PlantId is { } plantId ? plants.GetValueOrDefault(plantId) : null;
            var factor = SupplierOfferUnits.Factor(o.PurchaseUnitCode, row.product.BaseUnitCode, conversions);
            var purchaseQuantity = quantity / factor;
            var normalizedBaseRate = factor is { } f ? SupplierOfferComparison.ToBaseRate(o.Rate, f) : (decimal?)null;
            var status = !o.Active || !row.product.IsActive || !row.supplier.IsActive || !row.supplierRole ||
                o.PlantId.HasValue && plant?.IsActive != true || o.Availability == "Unavailable" ? "Unavailable"
                : o.EffectiveTo < date ? "Expired"
                : o.EffectiveFrom > date || o.Availability != "Confirmed" || !quantity.HasValue ||
                  !purchaseQuantity.HasValue || purchaseQuantity < o.MinimumQuantity ||
                  !SupplierOfferComparison.CoversArea(o.ServiceArea, site?.City, site?.StateCode) ? "Incomplete" : "Eligible";
            SupplierOfferComparison.Cost? cost = null;
            if (status == "Eligible")
            {
                try { cost = SupplierOfferComparison.Calculate(purchaseQuantity!.Value, o.Rate, o.Discount,
                    o.Freight, o.Loading, o.Unloading, o.Pumping, o.OtherCharges, o.Tax, o.RecoverableTax); }
                catch (Exception error) when (error is ArgumentException or OverflowException) { status = "Incomplete"; }
                if (cost is null) status = "Incomplete";
            }
            return new { o.OfferId, o.BranchId, o.ProductId, productName = row.product.Name, o.SupplierPartyId,
                supplierName = row.supplier.TradeName ?? row.supplier.LegalName, o.PlantId, plantName = plant?.Name,
                o.PurchaseUnitCode, o.Rate, o.EffectiveFrom, o.EffectiveTo, o.MinimumQuantity, o.LeadTimeDays,
                o.PaymentTerms, o.Freight, o.Discount, o.Loading, o.Unloading, o.Pumping, o.OtherCharges, o.Tax,
                o.RecoverableTax, o.ServiceArea, o.Availability, o.Preferred, o.Active, o.Version,
                status, normalizedBaseRate, baseUnitCode = row.product.BaseUnitCode, landedCost = cost?.Landed,
                effectiveUnitCost = cost is null ? (decimal?)null : decimal.Round(cost.Landed / quantity!.Value, 4),
                expectedContribution = salesValue - cost?.Landed,
                expectedMarginPercent = salesValue > 0 && cost is not null
                    ? decimal.Round((salesValue.Value - cost.Landed) / salesValue.Value * 100m, 2) : (decimal?)null, canEdit };
        }));
    }

    internal static async Task<IResult> Save(Guid? id, SupplierOfferWrite r, BerynxDbContext db, ITenantModuleAccess access,
        ICurrentTenantContext tenant, CancellationToken ct, bool validateOnly = false)
    {
        var actor = (await access.CurrentUser(ct)).UserId;
        if (!await Allowed(access, actor, r.BranchId, true, ct)) return Results.Forbid();
        var unit = r.PurchaseUnitCode?.Trim().ToUpperInvariant() ?? "";
        var availability = r.Availability?.Trim() ?? "Unknown";
        decimal?[] money = [r.Discount, r.Freight, r.Loading, r.Unloading, r.Pumping, r.OtherCharges, r.Tax, r.RecoverableTax];
        if (r.Rate < 0 || r.MinimumQuantity < 0 || r.LeadTimeDays < 0 || r.EffectiveFrom == default || r.EffectiveTo < r.EffectiveFrom ||
            money.Any(x => x < 0 || x >= 10000000000000000m) || r.RecoverableTax > r.Tax ||
            r.Rate >= 100000000000000m || r.MinimumQuantity >= 100000000000000m ||
            r.PaymentTerms?.Length > 1000 || r.ServiceArea?.Length > 160 || availability is not ("Unknown" or "Confirmed" or "Unavailable"))
            throw new ValidationException("Check offer dates, availability, quantities and commercial amounts.");
        var company = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = JsonSerializer.Deserialize<Setup>(company.Configuration, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? new Setup();
        if (!setup.Branches.Any(x => x.Id == r.BranchId) ||
            !await db.Set<M03Party>().AnyAsync(x => x.PartyId == r.SupplierPartyId && x.IsActive, ct) ||
            !await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == r.SupplierPartyId && x.RoleCode == "Supplier", ct) ||
            !await db.Set<M03Product>().AnyAsync(x => x.ProductId == r.ProductId && x.IsActive, ct) ||
            !await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == unit && x.IsActive, ct) ||
            r.PlantId is { } plant && !await db.Set<M03Plant>().AnyAsync(x => x.PlantId == plant && x.IsActive &&
                x.SupplierPartyId == r.SupplierPartyId && (x.BranchId == null || x.BranchId == r.BranchId), ct))
            throw new ValidationException("Choose an active supplier, product and unit, and a plant available to this branch.");
        var o = id.HasValue ? await db.Set<M07SupplierOffer>().SingleOrDefaultAsync(x => x.OfferId == id && x.BranchId == r.BranchId, ct)
            : new M07SupplierOffer { TenantId = tenant.TenantId, OfferId = Guid.NewGuid(), BranchId = r.BranchId };
        if (o is null) return Results.NotFound();
        if (id.HasValue && o.Version != r.Version) return Results.Conflict(new { detail = "The offer changed. Reload before editing." });
        if (validateOnly) return Results.NoContent();
        var before = id.HasValue ? JsonSerializer.Serialize(o) : null;
        o.SupplierPartyId = r.SupplierPartyId; o.ProductId = r.ProductId; o.PlantId = r.PlantId;
        o.PurchaseUnitCode = unit; o.Rate = r.Rate; o.EffectiveFrom = r.EffectiveFrom; o.EffectiveTo = r.EffectiveTo;
        o.MinimumQuantity = r.MinimumQuantity; o.LeadTimeDays = r.LeadTimeDays; o.PaymentTerms = r.PaymentTerms?.Trim() ?? "";
        o.Discount = r.Discount; o.Freight = r.Freight; o.Loading = r.Loading; o.Unloading = r.Unloading; o.Pumping = r.Pumping;
        o.OtherCharges = r.OtherCharges; o.Tax = r.Tax; o.RecoverableTax = r.RecoverableTax;
        o.ServiceArea = r.ServiceArea?.Trim() ?? ""; o.Availability = availability; o.Preferred = r.Preferred; o.Active = r.Active;
        if (id.HasValue) o.Version++; else db.Add(o);
        db.Add(new M07Activity { TenantId = tenant.TenantId, ActivityId = Guid.NewGuid(), ActorUserId = actor,
            EntityType = "SupplierOffer", EntityId = o.OfferId, Action = id.HasValue ? "Offer updated" : "Offer created",
            DetailJson = JsonSerializer.Serialize(new { before, after = o }), At = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        return Results.Ok(o);
    }

    internal static async Task<bool> Allowed(ITenantModuleAccess access, Guid actor, Guid branch, bool write, CancellationToken ct) =>
        await Allowed(access, actor, branch, write ? ManageSourcing : ViewSourcing, write, ct);

    private static async Task<bool> Allowed(ITenantModuleAccess access, Guid actor, Guid branch, string permission, bool write, CancellationToken ct) =>
        await access.CanAccess("M07", actor, permission, branch, null, null, ct, write) &&
        await access.CanAccess("M07", actor, "global.view_cost", branch, null, null, ct, write: false);
}
