using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Masters;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Masters.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    public async Task<ApplicationResult> CreatePlant(M02User user, PlantWrite request, CancellationToken ct)
    {
        await ValidateNewPlant(request, ct);
        var plant = AddPlant(user, request, "Create");
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/plants/{plant.PlantId}", plant);
    }

    private async Task ValidateNewPlant(PlantWrite request, CancellationToken ct)
    {
        ValidatePlant(request);
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.SupplierPartyId && x.IsActive, ct) ||
            !await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == request.SupplierPartyId && x.RoleCode == "Supplier", ct))
            throw new ValidationException("Link the plant to an active supplier party.");
    }

    private M03Plant AddPlant(M02User user, PlantWrite request, string action)
    {
        var plant = new M03Plant
        {
            TenantId = user.TenantId,
            PlantId = Guid.NewGuid(),
            SupplierPartyId = request.SupplierPartyId,
            BranchId = request.BranchId,
            Name = request.Name.Trim(),
            Address = request.Address.Trim(),
            City = request.City.Trim(),
            StateCode = MasterNormalizationPolicy.NormalizeState(request.StateCode),
            CapacityPerHour = request.CapacityPerHour,
            GradesJson = JsonSerializer.Serialize(request.Grades ?? []),
            IsActive = true,
            Version = 1
        };
        db.Add(plant);
        masters.Audit(user, action, "M03Plant", plant.PlantId, null, plant);
        return plant;
    }

    public async Task<object> UpdatePlant(M02User user, Guid plantId, PlantWrite request, CancellationToken ct)
    {
        var plant = await db.Set<M03Plant>().SingleOrDefaultAsync(x => x.PlantId == plantId, ct)
            ?? throw new KeyNotFoundException("Plant was not found.");
        await masters.RequireBranch(user, "masters.edit", plant.BranchId, plant.PlantId, ct);
        await masters.RequireBranch(user, "masters.edit", request.BranchId, plant.PlantId, ct);
        if (plant.Version != request.Version) throw new DbUpdateConcurrencyException();
        ValidatePlant(request);
        if (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == request.SupplierPartyId && x.IsActive, ct) ||
            !await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == request.SupplierPartyId && x.RoleCode == "Supplier", ct))
            throw new ValidationException("Link the plant to an active supplier party.");
        var before = new { plant.SupplierPartyId, plant.Name, plant.Address, plant.City, plant.StateCode, plant.BranchId };
        plant.SupplierPartyId = request.SupplierPartyId;
        plant.BranchId = request.BranchId;
        plant.Name = request.Name.Trim();
        plant.Address = request.Address.Trim();
        plant.City = request.City.Trim();
        plant.StateCode = MasterNormalizationPolicy.NormalizeState(request.StateCode);
        plant.CapacityPerHour = request.CapacityPerHour;
        plant.GradesJson = JsonSerializer.Serialize(request.Grades ?? []);
        plant.Version++;
        masters.Audit(user, "Update", "M03Plant", plant.PlantId, before, plant);
        await db.SaveChangesAsync(ct);
        return plant;
    }

    public async Task DeactivatePlant(M02User user, Guid plantId, long version, CancellationToken ct)
    {
        await StagePlantDeactivation(user, plantId, version, "Deactivate", ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task StagePlantDeactivation(M02User user, Guid plantId, long version, string action, CancellationToken ct)
    {
        var plant = await db.Set<M03Plant>().SingleOrDefaultAsync(x => x.PlantId == plantId, ct)
            ?? throw new KeyNotFoundException("Plant was not found.");
        await masters.RequireBranch(user, "masters.deactivate", plant.BranchId, plant.PlantId, ct);
        if (plant.Version != version) throw new DbUpdateConcurrencyException();
        plant.IsActive = false;
        plant.Version++;
        masters.Audit(user, action, "M03Plant", plant.PlantId,
            new { isActive = true }, new { isActive = false });
    }

    public async Task<ApplicationResult> CreateProduct(M02User user, ProductWrite request, CancellationToken ct)
    {
        ValidateProduct(request);
        if (!await db.Set<M03Unit>().AnyAsync(x => x.UnitCode == request.BaseUnitCode && x.IsActive, ct))
            throw new ValidationException("Select an active base unit.");
        var suppliedCode = MasterNormalizationPolicy.Clean(request.Code)?.ToUpperInvariant();
        await using var transaction = suppliedCode is null ? await db.Database.BeginTransactionAsync(ct) : null;
        var code = suppliedCode ?? await AllocateProductCode(user.TenantId, ct);
        if (suppliedCode is not null && await db.Set<M03Product>().AnyAsync(x => x.Code == code, ct))
            throw new ValidationException("A product with this code already exists.");
        var product = new M03Product
        {
            TenantId = user.TenantId,
            ProductId = Guid.NewGuid(),
            Code = code,
            Name = request.Name.Trim(),
            Category = request.Category,
            HsnCode = request.HsnCode.Trim(),
            BaseUnitCode = request.BaseUnitCode.Trim().ToUpperInvariant(),
            CategoryAttributesJson = MasterNormalizationPolicy.NormalizeProductAttributes(
                request.Category, request.CategoryAttributesJson),
            QualityReference = request.QualityReference.Trim(),
            Traceable = request.Traceable,
            Version = 1,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(product);
        masters.Audit(user, "Create", "M03Product", product.ProductId, null, product);
        await db.SaveChangesAsync(ct);
        if (transaction is not null) await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/products/{product.ProductId}", product);
    }

    public async Task<object> UpdateProduct(M02User user, Guid productId, ProductWrite request, CancellationToken ct)
    {
        ValidateProduct(request);
        var product = await db.Set<M03Product>().SingleOrDefaultAsync(x => x.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Product was not found.");
        if (product.Version != request.Version) throw new DbUpdateConcurrencyException();
        if (MasterNormalizationPolicy.Clean(request.Code) is { } suppliedCode &&
            !string.Equals(product.Code, suppliedCode, StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("The product code cannot be changed.");
        if (product.BaseUnitCode != request.BaseUnitCode &&
            await db.Set<M03PriceListLine>().AnyAsync(x => x.ProductId == productId, ct))
            throw new ValidationException("The base unit cannot change after a product is referenced by a price list.");
        var before = new
        {
            product.Name, product.HsnCode, product.BaseUnitCode,
            product.CategoryAttributesJson, product.Traceable
        };
        product.Name = request.Name.Trim();
        product.Category = request.Category;
        product.HsnCode = request.HsnCode.Trim();
        product.BaseUnitCode = request.BaseUnitCode.Trim().ToUpperInvariant();
        product.CategoryAttributesJson = MasterNormalizationPolicy.NormalizeProductAttributes(
            request.Category, request.CategoryAttributesJson);
        product.QualityReference = request.QualityReference.Trim();
        product.Traceable = request.Traceable;
        product.Version++;
        product.UpdatedAt = DateTimeOffset.UtcNow;
        masters.Audit(user, "Update", "M03Product", productId, before, product);
        await db.SaveChangesAsync(ct);
        return product;
    }

    public async Task DeactivateProduct(M02User user, Guid productId, long version, CancellationToken ct)
    {
        var product = await db.Set<M03Product>().SingleOrDefaultAsync(x => x.ProductId == productId, ct)
            ?? throw new KeyNotFoundException("Product was not found.");
        if (product.Version != version) throw new DbUpdateConcurrencyException();
        product.IsActive = false;
        product.Version++;
        masters.Audit(user, "Deactivate", "M03Product", productId,
            new { isActive = true }, new { isActive = false });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationResult> CreateTaxRate(M02User user, TaxRateWrite request, CancellationToken ct)
    {
        ValidateRatePeriod(request.RatePercent, request.EffectiveFrom, request.EffectiveTo, request.Reason);
        if (string.IsNullOrWhiteSpace(request.HsnCode) || request.HsnCode.Length > 16)
            throw new ValidationException("Enter an HSN code of at most 16 characters.");
        if (await db.Set<M03TaxRate>().AnyAsync(x => x.HsnCode == request.HsnCode.Trim() &&
                x.EffectiveFrom == request.EffectiveFrom, ct))
            throw new ValidationException("A tax rate already exists for this HSN and effective-from date.");
        await EnsureNoTaxOverlap(request.HsnCode.Trim(), request.EffectiveFrom, request.EffectiveTo, null, ct);
        var rate = new M03TaxRate
        {
            TenantId = user.TenantId,
            TaxRateId = Guid.NewGuid(),
            HsnCode = request.HsnCode.Trim(),
            RatePercent = request.RatePercent,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Reason = request.Reason.Trim(),
            IsApproved = true,
            Version = 1,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Add(rate);
        masters.Audit(user, "Create", "M03TaxRate", rate.TaxRateId, null, rate, request.Reason);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/tax-rates/{rate.TaxRateId}", rate);
    }

    public async Task DeactivateTaxRate(M02User user, Guid taxRateId, long version, CancellationToken ct)
    {
        var rate = await db.Set<M03TaxRate>().SingleOrDefaultAsync(x => x.TaxRateId == taxRateId, ct)
            ?? throw new KeyNotFoundException("Tax rate was not found.");
        if (rate.Version != version) throw new DbUpdateConcurrencyException();
        var before = new { rate.IsActive, rate.Version };
        rate.IsActive = false;
        rate.Version++;
        masters.Audit(user, "Deactivate", "M03TaxRate", taxRateId, before,
            new { rate.IsActive, rate.Version });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApplicationResult> CreateCategoryTaxOverride(
        M02User user, CategoryTaxOverrideWrite request, CancellationToken ct)
    {
        ValidateRatePeriod(request.RatePercent, request.EffectiveFrom, request.EffectiveTo, request.Reason);
        if (string.IsNullOrWhiteSpace(request.CustomerCategory) || request.CustomerCategory.Length > 80)
            throw new ValidationException("Select a customer category.");
        if (!await db.Set<M03Product>().AnyAsync(x => x.ProductId == request.ProductId && x.IsActive, ct))
            throw new KeyNotFoundException("Product was not found.");
        await EnsureCategoryTaxNoOverlap(request.ProductId, request.CustomerCategory, request.EffectiveFrom,
            request.EffectiveTo, null, ct);
        var row = new M03CategoryTaxOverride
        {
            TenantId = user.TenantId,
            OverrideId = Guid.NewGuid(),
            ProductId = request.ProductId,
            CustomerCategory = request.CustomerCategory.Trim(),
            RatePercent = request.RatePercent,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Reason = request.Reason.Trim(),
            IsApproved = true,
            ApprovedBy = user.Email ?? user.UserId.ToString(),
            ApprovedAt = DateTimeOffset.UtcNow
        };
        db.Add(row);
        masters.Audit(user, "ApproveAndCreate", "M03CategoryTaxOverride", row.OverrideId, null, row, request.Reason);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/category-tax-overrides/{row.OverrideId}", row);
    }

    public async Task<ApplicationResult> CreatePriceList(M02User user, PriceListWrite request, CancellationToken ct)
    {
        ValidatePriceList(request);
        await EnsurePriceListNoOverlap(request, null, ct);
        var row = new M03PriceList
        {
            TenantId = user.TenantId,
            PriceListId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            CustomerPartyId = request.CustomerPartyId,
            CustomerGroup = MasterNormalizationPolicy.Clean(request.CustomerGroup),
            IsDefault = request.IsDefault,
            PriceBasis = request.PriceBasis,
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
            IsActive = true,
            Version = 1
        };
        db.Add(row);
        masters.Audit(user, "Create", "M03PriceList", row.PriceListId, null, row);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/price-lists/{row.PriceListId}", row);
    }

    public async Task<object> UpdatePriceList(
        M02User user, Guid priceListId, PriceListWrite request, CancellationToken ct)
    {
        ValidatePriceList(request);
        var row = await db.Set<M03PriceList>().SingleOrDefaultAsync(x => x.PriceListId == priceListId, ct)
            ?? throw new KeyNotFoundException("Price list was not found.");
        if (row.Version != request.Version) throw new DbUpdateConcurrencyException();
        await EnsurePriceListNoOverlap(request, priceListId, ct);
        var before = new
        {
            row.Name, row.CustomerPartyId, row.CustomerGroup, row.IsDefault,
            row.PriceBasis, row.ValidFrom, row.ValidTo
        };
        row.Name = request.Name.Trim();
        row.CustomerPartyId = request.CustomerPartyId;
        row.CustomerGroup = MasterNormalizationPolicy.Clean(request.CustomerGroup);
        row.IsDefault = request.IsDefault;
        row.PriceBasis = request.PriceBasis;
        row.ValidFrom = request.ValidFrom;
        row.ValidTo = request.ValidTo;
        row.Version++;
        masters.Audit(user, "Update", "M03PriceList", priceListId, before, row);
        await db.SaveChangesAsync(ct);
        return row;
    }

    public async Task DeactivatePriceList(M02User user, Guid priceListId, long version, CancellationToken ct)
    {
        var row = await db.Set<M03PriceList>().SingleOrDefaultAsync(x => x.PriceListId == priceListId, ct)
            ?? throw new KeyNotFoundException("Price list was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, "Deactivate", "M03PriceList", priceListId,
            new { isActive = true }, new { row.IsActive, row.Version });
        await db.SaveChangesAsync(ct);
    }

    public async Task<object> UpsertPriceLine(
        M02User user, Guid priceListId, PriceLineWrite request, CancellationToken ct)
    {
        ValidatePriceLine(request);
        var canViewCost = await masters.HasPermission(user.UserId, "global.view_cost", ct);
        if (!canViewCost && (request.MinimumRate is not null || request.MinimumMarginPercent is not null))
            throw new UnauthorizedAccessException("Only users with view_cost can manage minimum-rate and margin guards.");
        if (!await db.Set<M03PriceList>().AnyAsync(x => x.PriceListId == priceListId && x.IsActive, ct) ||
            !await db.Set<M03Product>().AnyAsync(x => x.ProductId == request.ProductId && x.IsActive, ct))
            throw new KeyNotFoundException("Price list or product was not found.");
        var row = await db.Set<M03PriceListLine>().SingleOrDefaultAsync(
            x => x.PriceListId == priceListId && x.ProductId == request.ProductId, ct);
        var isNew = row is null;
        if (row is not null && row.Version != request.Version) throw new DbUpdateConcurrencyException();
        var before = row is null ? null : new { row.Rate, row.MinimumRate, row.MinimumMarginPercent };
        if (row is null)
        {
            row = new M03PriceListLine
            {
                TenantId = user.TenantId,
                PriceListLineId = Guid.NewGuid(),
                PriceListId = priceListId,
                ProductId = request.ProductId,
                Version = 1
            };
            db.Add(row);
        }
        row.Rate = request.Rate;
        if (canViewCost)
        {
            row.MinimumRate = request.MinimumRate;
            row.MinimumMarginPercent = request.MinimumMarginPercent;
        }
        if (!isNew) row.Version++;
        masters.Audit(user, isNew ? "Create" : "Update", "M03PriceListLine",
            row.PriceListLineId, before, row);
        await db.SaveChangesAsync(ct);
        var showCost = await masters.HasPermission(user.UserId, "global.view_cost", ct);
        return new
        {
            row.PriceListLineId,
            row.PriceListId,
            row.ProductId,
            row.Rate,
            row.Version,
            minimumRate = showCost ? row.MinimumRate : null,
            minimumMarginPercent = showCost ? row.MinimumMarginPercent : null
        };
    }

    public async Task<ApplicationResult> RequestPriceApproval(
        M02User user, PriceApprovalWrite request, CancellationToken ct)
    {
        if (request.ProposedRate < 0 || request.Quantity <= 0 ||
            string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Length > 500)
            throw new ValidationException("Enter a non-negative rate, positive quantity and approval reason.");
        var price = await masters.ResolvePrice(request.CustomerPartyId, request.ProductId,
            DateOnly.FromDateTime(DateTime.UtcNow), ct);
        var line = await db.Set<M03PriceListLine>().SingleAsync(
            x => x.PriceListId == price.PriceListId && x.ProductId == request.ProductId, ct);
        var requiresApproval =
            (line.MinimumRate is not null && request.ProposedRate < line.MinimumRate) ||
            (line.MinimumMarginPercent is not null && request.MarginPercent is not null &&
                request.MarginPercent < line.MinimumMarginPercent);
        if (!requiresApproval)
            return ApplicationResult.Ok(new { approvalRequired = false, price });
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            request.CustomerPartyId,
            request.ProductId,
            listRate = line.Rate,
            request.ProposedRate,
            request.Quantity,
            request.MarginPercent,
            request.Reason,
            priceSnapshot = price
        });
        var requestId = await approvals.Submit(new ApprovalSubmission(
            "M03PriceOverride", Guid.NewGuid(), null, null, user.UserId,
            request.ProposedRate * request.Quantity, null, request.MarginPercent, null, snapshot), ct);
        return requestId is null
            ? ApplicationResult.Conflict(new { detail = "No active M02 pricing approval rule is configured; the below-minimum rate is blocked." })
            : ApplicationResult.Accepted($"/api/v1/m02/approvals/{requestId}", new { approvalRequired = true, approvalRequestId = requestId });
    }

    public async Task<ApplicationResult> CreateRmcRateCard(M02User user, RmcRateWrite request, CancellationToken ct)
    {
        if (request.Rate < 0 || string.IsNullOrWhiteSpace(request.Grade) ||
            string.IsNullOrWhiteSpace(request.SlumpBand) || string.IsNullOrWhiteSpace(request.PumpType) ||
            request.EffectiveTo < request.EffectiveFrom ||
            request.PriceBasis is not ("ExPlant" or "Delivered" or "Site"))
            throw new ValidationException("Enter a valid rate-card key, rate and effective period.");
        var product = await db.Set<M03Product>().SingleOrDefaultAsync(x =>
            x.ProductId == request.ProductId && x.Category == "RMC" && x.IsActive, ct)
            ?? throw new ValidationException("RMC rate cards require an active RMC product.");
        foreach (var chargeTypeId in new[] { request.AdmixtureChargeTypeId, request.PumpChargeTypeId }.Where(x => x.HasValue))
            if (!await db.Set<M03ChargeType>().AnyAsync(x => x.ChargeTypeId == chargeTypeId && x.IsActive, ct))
                throw new ValidationException("Configure active admixture and pump surcharge charge types first.");
        var rows = db.Set<M03RmcRateCard>().Where(x => x.ProductId == product.ProductId &&
            x.Grade == request.Grade.Trim() && x.SlumpBand == request.SlumpBand.Trim() &&
            x.AdmixtureCode == request.AdmixtureCode.Trim() && x.PumpType == request.PumpType.Trim() &&
            x.PriceBasis == request.PriceBasis &&
            x.IsActive);
        if (await rows.AnyAsync(x =>
                (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom) &&
                (request.EffectiveTo == null || x.EffectiveFrom <= request.EffectiveTo), ct))
            throw new ValidationException("This exact RMC rate-card key already has an overlapping effective period.");
        var row = new M03RmcRateCard
        {
            TenantId = user.TenantId,
            RateCardId = Guid.NewGuid(),
            ProductId = request.ProductId,
            Grade = request.Grade.Trim(),
            SlumpBand = request.SlumpBand.Trim(),
            AdmixtureCode = request.AdmixtureCode.Trim(),
            PumpType = request.PumpType.Trim(),
            PriceBasis = request.PriceBasis,
            Rate = request.Rate,
            AdmixtureChargeTypeId = request.AdmixtureChargeTypeId,
            PumpChargeTypeId = request.PumpChargeTypeId,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            IsApproved = true
        };
        db.Add(row);
        masters.Audit(user, "ApproveAndCreate", "M03RmcRateCard", row.RateCardId, null, row);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m03/rmc-rate-cards/{row.RateCardId}", row);
    }

    public async Task DeactivateRmcRateCard(M02User user, Guid rateCardId, long version, CancellationToken ct)
    {
        var row = await db.Set<M03RmcRateCard>().SingleOrDefaultAsync(x => x.RateCardId == rateCardId, ct)
            ?? throw new KeyNotFoundException("RMC rate card was not found.");
        if (row.Version != version) throw new DbUpdateConcurrencyException();
        row.IsActive = false;
        row.Version++;
        masters.Audit(user, "Deactivate", "M03RmcRateCard", rateCardId,
            new { isActive = true }, new { row.IsActive, row.Version });
        await db.SaveChangesAsync(ct);
    }

    private static void ValidatePlant(PlantWrite request)
    {
        if (request.SupplierPartyId == Guid.Empty || string.IsNullOrWhiteSpace(request.Name) ||
            request.Name.Length > 160 || string.IsNullOrWhiteSpace(request.Address) ||
            request.Address.Length > 500 || string.IsNullOrWhiteSpace(request.City) ||
            request.City.Length > 100 || request.CapacityPerHour is < 0 ||
            (request.Grades ?? []).Any(string.IsNullOrWhiteSpace))
            throw new ValidationException("Check supplier, plant name/location, capacity and grade values.");
        _ = MasterNormalizationPolicy.NormalizeState(request.StateCode);
    }

    private async Task<string> AllocateProductCode(Guid tenantId, CancellationToken ct)
    {
        var year = DateTime.UtcNow.Year;
        while (true)
        {
            var code = await CalendarDocumentNumbers.Assign(db, tenantId, CalendarDocument.Product, year, ct);
            if (!db.Set<M03Product>().Local.Any(product => product.Code == code) &&
                !await db.Set<M03Product>().AnyAsync(product => product.Code == code, ct))
                return code;
        }
    }

    private static void ValidateProduct(ProductWrite request)
    {
        if (MasterNormalizationPolicy.Clean(request.Code)?.Length > 64 ||
            string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 180 ||
            string.IsNullOrWhiteSpace(request.HsnCode) || request.HsnCode.Length > 16 ||
            string.IsNullOrWhiteSpace(request.BaseUnitCode) || request.BaseUnitCode.Length > 16 ||
            request.QualityReference.Length > 500)
            throw new ValidationException("Enter a product name, HSN, base unit and valid quality reference. An existing code may contain up to 64 characters.");
    }

    private static void ValidateRatePeriod(decimal rate, DateOnly from, DateOnly? to, string reason)
    {
        if (rate is < 0 or > 100 || to < from || string.IsNullOrWhiteSpace(reason) || reason.Length > 500)
            throw new ValidationException("Enter a 0–100% rate, valid effective dates and a reason.");
    }

    private async Task EnsureNoTaxOverlap(
        string hsn, DateOnly from, DateOnly? to, Guid? excluding, CancellationToken ct)
    {
        var rows = db.Set<M03TaxRate>().Where(x => x.HsnCode == hsn && x.IsActive);
        if (excluding is { } id) rows = rows.Where(x => x.TaxRateId != id);
        if (await rows.AnyAsync(x => (x.EffectiveTo == null || x.EffectiveTo >= from) &&
                (to == null || x.EffectiveFrom <= to), ct))
            throw new ValidationException("Effective-dated tax-rate periods cannot overlap for the same HSN.");
    }

    private async Task EnsureCategoryTaxNoOverlap(
        Guid productId, string category, DateOnly from, DateOnly? to, Guid? excluding, CancellationToken ct)
    {
        var rows = db.Set<M03CategoryTaxOverride>().Where(x =>
            x.ProductId == productId && x.CustomerCategory == category);
        if (excluding is { } id) rows = rows.Where(x => x.OverrideId != id);
        if (await rows.AnyAsync(x => (x.EffectiveTo == null || x.EffectiveTo >= from) &&
                (to == null || x.EffectiveFrom <= to), ct))
            throw new ValidationException("Effective-dated overrides cannot overlap for this product/customer category.");
    }

    private static void ValidatePriceList(PriceListWrite request)
    {
        var scopes = (request.CustomerPartyId.HasValue ? 1 : 0) +
                     (!string.IsNullOrWhiteSpace(request.CustomerGroup) ? 1 : 0) +
                     (request.IsDefault ? 1 : 0);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 160 || scopes != 1 ||
            request.ValidTo < request.ValidFrom ||
            request.PriceBasis is not ("ExPlant" or "Delivered" or "Site"))
            throw new ValidationException("A price list requires one scope (customer, group or default) and valid effective dates.");
    }

    private async Task EnsurePriceListNoOverlap(PriceListWrite request, Guid? excluding, CancellationToken ct)
    {
        if (request.CustomerPartyId is { } partyId &&
            !await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == partyId && x.RoleCode == "Customer", ct))
            throw new ValidationException("A customer-specific price list requires a customer party.");
        var lists = db.Set<M03PriceList>().Where(x => x.IsActive && x.PriceBasis == request.PriceBasis);
        if (excluding is { } id) lists = lists.Where(x => x.PriceListId != id);
        lists = request.CustomerPartyId is { } customer
            ? lists.Where(x => x.CustomerPartyId == customer)
            : request.CustomerGroup is { Length: > 0 } group
                ? lists.Where(x => x.CustomerGroup == group)
                : lists.Where(x => x.IsDefault);
        if (await lists.AnyAsync(x => (x.ValidTo == null || x.ValidTo >= request.ValidFrom) &&
                (request.ValidTo == null || x.ValidFrom <= request.ValidTo), ct))
            throw new ValidationException("Price-list validity periods for the same scope cannot overlap.");
    }

    private static void ValidatePriceLine(PriceLineWrite request)
    {
        if (request.Rate < 0 || request.MinimumRate is < 0 ||
            request.MinimumMarginPercent is < 0 or > 100)
            throw new ValidationException("Enter a non-negative rate and minimum rate, and margin from 0 to 100%.");
    }
}
