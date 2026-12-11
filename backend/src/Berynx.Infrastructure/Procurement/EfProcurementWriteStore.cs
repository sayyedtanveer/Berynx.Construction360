using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Procurement;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementWriteStore(
    BerynxDbContext db,
    ITenantModuleAccess access,
    IM02ApprovalEngine approvals,
    IM12PostingEngine posting) : IProcurementWriteStore, IM07SupplierInvoices, IM07SupplierPayments, IDirectSiteReceiptOptions
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreatePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, M07PurchaseOrderWrite request, CancellationToken ct)
    {
        var duplicate = await db.Set<M07PurchaseOrder>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), ct);
        if (duplicate is not null)
        {
            if (duplicate.BranchId != request.BranchId ||
                duplicate.SupplierPartyId != request.SupplierPartyId ||
                duplicate.SourceSalesOrderId != request.SourceSalesOrderId ||
                !await access.CanAccess("M07", actorUserId, "m07.purchase_orders.view",
                    duplicate.BranchId, null, null, ct, write: false))
                return ApplicationResult.Conflict(new { detail = "The idempotency key was already used for a different purchase order." });
            return ApplicationResult.Ok(new { duplicate.PurchaseOrderId, duplicate.Number, duplicate.Status, duplicate = true });
        }
        if (!await access.CanAccess("M07", actorUserId, "m07.purchase_orders.create",
                request.BranchId, null, actorUserId, ct))
            throw new UnauthorizedAccessException("The requested branch is outside your assignment scope.");

        var supplier = await db.Set<M03Party>().AsNoTracking().SingleOrDefaultAsync(
            x => x.PartyId == request.SupplierPartyId && x.IsActive, ct)
            ?? throw new ValidationException("Choose an active M03 supplier.");
        if (!await db.Set<M03PartyRole>().AnyAsync(
                x => x.PartyId == supplier.PartyId && x.RoleCode == "Supplier", ct))
            throw new ValidationException("The selected party is not an M03 supplier.");
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branch = setup.Branches.SingleOrDefault(x => x.Id == request.BranchId)
            ?? throw new ValidationException("Choose a branch configured for this tenant.");
        var site = request.SiteId is { } siteId
            ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(
                x => x.SiteId == siteId && x.Status == "Active", ct)
              ?? throw new ValidationException("Choose an active delivery site.")
            : null;
        if (site?.BranchId is { } siteBranch && siteBranch != request.BranchId)
            throw new ValidationException("The delivery site belongs to another branch.");

        M06SalesOrder? sourceOrder = null;
        if (request.SourceSalesOrderId is { } orderId)
        {
            sourceOrder = await db.Set<M06SalesOrder>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.SalesOrderId == orderId, ct)
                ?? throw new ValidationException("The source sales order was not found.");
            if (sourceOrder.Status is not ("Confirmed" or "In fulfilment"))
                throw new ValidationException("A purchase order can only be raised from a confirmed sales order.");
            if (!await access.CanAccess("M06", actorUserId, "m06.orders.view",
                    sourceOrder.BranchId, null, sourceOrder.SalesOwnerUserId, ct, write: false))
                return ApplicationResult.NotFound();
            if (sourceOrder.BranchId != request.BranchId)
                throw new ValidationException("Purchase and source sales order must use the same branch.");
            if (site is not null && sourceOrder.SiteId != site.SiteId)
                throw new ValidationException("The purchase-order site must match the source sales order.");
        }
        else if (request.Lines.Any(x => x.SourceSalesOrderLineId is not null))
            throw new ValidationException("Source order lines require a source sales order.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var orderIdNew = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var order = new M07PurchaseOrder
        {
            TenantId = tenantId, PurchaseOrderId = orderIdNew,
            Number = await AllocateNumber(tenantId, request.BranchId, "PurchaseOrder",
                request.OrderDate, branch.Id, "PurchaseOrder", setup, ct),
            OrderDate = request.OrderDate, BranchId = request.BranchId,
            SupplierPartyId = supplier.PartyId,
            SupplierNameSnapshot = supplier.TradeName ?? supplier.LegalName,
            SupplierGstinSnapshot = supplier.Gstin ?? "",
            SourceSalesOrderId = sourceOrder?.SalesOrderId,
            SiteId = site?.SiteId ?? sourceOrder?.SiteId,
            Status = "Draft", ExpectedDate = request.ExpectedDate,
            PaymentTermsSnapshot = request.PaymentTerms.Trim(),
            DeliveryTermsSnapshot = request.DeliveryTerms.Trim(),
            Notes = request.Notes?.Trim() ?? "",
            IdempotencyKey = request.IdempotencyKey.Trim(),
            CreatedByUserId = actorUserId,
            CreatedAt = now, UpdatedAt = now
        };
        var lines = new List<M07PurchaseOrderLine>();
        var selectedOffers = new List<PurchaseOfferSelection>();
        var offerCharges = new List<M07PurchaseOrderChargeWrite>();
        var offerChargeTax = new List<M07PurchaseOrderCharge>();
        var offerPaymentTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var deliverySite = site;
        if (deliverySite is null && sourceOrder?.SiteId is { } sourceSiteId && request.Lines.Any(x => x.SupplierOfferId.HasValue))
            deliverySite = await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x =>
                x.SiteId == sourceSiteId && x.Status == "Active" && (x.BranchId == null || x.BranchId == request.BranchId), ct);
        foreach (var input in request.Lines)
        {
            M07SupplierOffer? commercialOffer = null;
            var product = await db.Set<M03Product>().AsNoTracking().SingleOrDefaultAsync(
                x => x.ProductId == input.ProductId && x.IsActive, ct)
                ?? throw new ValidationException("A selected product is inactive or unavailable.");
            if (input.SupplierOfferId is { } offerId)
            {
                if (!await access.CanAccess("M07", actorUserId, "m07.supplier_comparison.view", request.BranchId, null, null, ct, write: false))
                    return ApplicationResult.Forbid();
                if (!await access.CanAccess("M07", actorUserId, "global.view_cost", request.BranchId, null, null, ct, write: false))
                    return ApplicationResult.Forbid();
                var offer = await db.Set<M07SupplierOffer>().AsNoTracking().SingleOrDefaultAsync(x =>
                    x.OfferId == offerId && x.BranchId == request.BranchId && x.SupplierPartyId == supplier.PartyId &&
                    x.ProductId == product.ProductId, ct)
                    ?? throw new ValidationException("Choose an offer for the selected supplier, branch and product.");
                var deliveryDate = request.ExpectedDate ?? request.OrderDate;
                var conversions = await SupplierOfferUnits.Read(db, [offer.PurchaseUnitCode, product.BaseUnitCode], ct);
                var factor = SupplierOfferUnits.Factor(offer.PurchaseUnitCode, product.BaseUnitCode, conversions);
                if (offer.Version != input.SupplierOfferVersion || !OfferIsCurrent(offer, deliveryDate) ||
                    !factor.HasValue || input.Quantity / factor < offer.MinimumQuantity ||
                    !SupplierOfferComparison.CoversArea(offer.ServiceArea, deliverySite?.City, deliverySite?.StateCode) ||
                    offer.PlantId is { } plantId && !await db.Set<M03Plant>().AnyAsync(x => x.PlantId == plantId && x.IsActive &&
                        x.SupplierPartyId == supplier.PartyId && (x.BranchId == null || x.BranchId == request.BranchId), ct))
                    throw new ValidationException("The supplier offer changed or does not apply to this quantity, unit or delivery date.");
                var baseRate = SupplierOfferComparison.ToBaseRate(offer.Rate, factor.Value);
                if (selectedOffers.Any(x => x.OfferId == offer.OfferId))
                    throw new ValidationException("Combine quantities for the same supplier offer so its fixed charges are applied once.");
                commercialOffer = offer;
                if (!string.IsNullOrWhiteSpace(offer.PaymentTerms)) offerPaymentTerms.Add(offer.PaymentTerms.Trim());
                var reason = EmptyToNull(input.SupplierRateOverrideReason);
                if (reason?.Length > 1000 || input.Rate != baseRate && reason is null)
                    throw new ValidationException("Enter a reason of up to 1,000 characters to override the agreed supplier rate.");
                selectedOffers.Add(new(offer.OfferId, offer.Version, product.ProductId, baseRate, input.Rate, reason,
                    offer.Rate, offer.PurchaseUnitCode, factor.Value, JsonSerializer.SerializeToElement(new
                    {
                        offer.PlantId, offer.PaymentTerms, offer.ServiceArea, offer.LeadTimeDays, offer.Discount,
                        offer.Freight, offer.Loading, offer.Unloading, offer.Pumping, offer.OtherCharges, offer.Tax, offer.RecoverableTax
                    }, Json)));
            }
            else if (input.SupplierOfferVersion.HasValue || !string.IsNullOrWhiteSpace(input.SupplierRateOverrideReason))
                throw new ValidationException("Select a supplier offer before confirming or overriding its rate.");
            M06SalesOrderLine? sourceLine = null;
            if (sourceOrder is not null)
            {
                if (input.SourceSalesOrderLineId is not { } sourceLineId)
                    throw new ValidationException("Every source purchase line must reference its M06 order line.");
                sourceLine = await db.Set<M06SalesOrderLine>().AsNoTracking().SingleOrDefaultAsync(
                    x => x.LineId == sourceLineId && x.SalesOrderId == sourceOrder.SalesOrderId, ct)
                    ?? throw new ValidationException("A selected line does not belong to the source sales order.");
                if (sourceLine.ProductId != product.ProductId)
                    throw new ValidationException("The purchase product does not match its source sales-order line.");
                var alreadyOrdered = await (
                    from purchaseLine in db.Set<M07PurchaseOrderLine>().AsNoTracking()
                    join purchaseOrder in db.Set<M07PurchaseOrder>().AsNoTracking()
                        on new { purchaseLine.TenantId, purchaseLine.PurchaseOrderId } equals
                           new { purchaseOrder.TenantId, purchaseOrder.PurchaseOrderId }
                    where purchaseLine.SourceSalesOrderLineId == sourceLine.LineId &&
                          purchaseOrder.Status != "Cancelled"
                    select (decimal?)(purchaseOrder.Status == "Closed"
                        ? purchaseLine.ReceivedQuantity
                        : purchaseLine.OrderedQuantity)
                ).SumAsync(ct) ?? 0m;
                if (alreadyOrdered + input.Quantity > sourceLine.OrderedQuantity)
                    throw new ValidationException("Purchase quantity across open POs exceeds the source sales-order line.");
            }
            var tax = await ResolvePurchaseTax(product, supplier, branch, request.OrderDate, ct);
            var material = decimal.Round(input.Quantity * input.Rate, 2, MidpointRounding.AwayFromZero);
            var discount = commercialOffer?.Discount ?? 0m;
            if (discount > material)
                throw new ValidationException("The supplier discount exceeds this line's material value.");
            var taxable = material - discount;
            var taxAmount = decimal.Round(taxable * tax.Rate / 100m, 2, MidpointRounding.AwayFromZero);
            if (commercialOffer is { } terms)
            {
                (string Name, decimal? Amount)[] amounts = [("Freight", terms.Freight), ("Loading", terms.Loading),
                    ("Unloading", terms.Unloading), ("Pumping", terms.Pumping), ("Other procurement charges", terms.OtherCharges)];
                if (terms.Discount is null || terms.Tax is null || amounts.Any(x => x.Amount is null))
                    throw new ValidationException("Complete the offer discount, charges and tax amounts before applying it to a purchase order.");
                offerCharges.AddRange(amounts.Where(x => x.Amount > 0)
                    .Select(x => new M07PurchaseOrderChargeWrite(x.Name, x.Amount!.Value, 0m)));
                var quotedChargeTax = terms.Tax.Value - taxAmount;
                var chargeBase = amounts.Sum(x => x.Amount!.Value);
                if (quotedChargeTax < 0 || quotedChargeTax > chargeBase)
                    throw new ValidationException("Quoted tax is inconsistent with the material GST and recorded charge amounts.");
                if (quotedChargeTax > 0)
                    offerChargeTax.Add(new M07PurchaseOrderCharge
                    {
                        TenantId = tenantId, ChargeId = Guid.NewGuid(), PurchaseOrderId = orderIdNew,
                        Description = "Quoted aggregate charge tax", TaxAmount = quotedChargeTax, Total = quotedChargeTax
                    });
            }
            lines.Add(new M07PurchaseOrderLine
            {
                TenantId = tenantId, PurchaseOrderLineId = Guid.NewGuid(),
                PurchaseOrderId = orderIdNew, SourceSalesOrderLineId = sourceLine?.LineId,
                ProductId = product.ProductId, ProductCodeSnapshot = product.Code,
                ProductNameSnapshot = product.Name, ProductCategorySnapshot = product.Category,
                UnitCode = product.BaseUnitCode, Traceable = product.Traceable,
                OrderedQuantity = input.Quantity, Rate = input.Rate, GstPercent = tax.Rate,
                TaxableAmount = taxable, TaxAmount = taxAmount, Total = taxable + taxAmount,
                TaxSnapshotJson = tax.Snapshot
            });
        }
        if (offerPaymentTerms.Count > 1)
            throw new ValidationException("Use separate purchase orders for offers with different payment terms.");
        if (offerCharges.Count + offerChargeTax.Count + request.Charges.Length > 100)
            throw new ValidationException("A purchase order supports up to 100 charges including supplier offer charges.");
        if (offerCharges.Any(offerCharge => request.Charges.Any(manual =>
                string.Equals(manual.Description.Trim(), offerCharge.Description, StringComparison.OrdinalIgnoreCase))))
            throw new ValidationException("Remove manual charges that duplicate charges from a selected supplier offer.");
        if (offerPaymentTerms.Count == 1) order.PaymentTermsSnapshot = offerPaymentTerms.Single();
        var charges = request.Charges.Concat(offerCharges).Select(input =>
        {
            var tax = decimal.Round(input.Amount * input.GstPercent / 100m, 2, MidpointRounding.AwayFromZero);
            return new M07PurchaseOrderCharge
            {
                TenantId = tenantId, ChargeId = Guid.NewGuid(), PurchaseOrderId = orderIdNew,
                Description = input.Description.Trim(), Amount = input.Amount, GstPercent = input.GstPercent,
                TaxAmount = tax, Total = input.Amount + tax
            };
        }).ToList();
        charges.AddRange(offerChargeTax);
        order.Subtotal = lines.Sum(x => x.TaxableAmount);
        order.ChargesTotal = charges.Sum(x => x.Amount);
        order.TaxTotal = lines.Sum(x => x.TaxAmount) + charges.Sum(x => x.TaxAmount);
        order.Total = lines.Sum(x => x.Total) + charges.Sum(x => x.Total);
        db.Add(order);
        db.AddRange(lines);
        db.AddRange(charges);
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", orderIdNew, "Draft created",
            new { order.Number, order.SourceSalesOrderId }, now));
        if (selectedOffers.Count != 0)
            db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", orderIdNew,
                "Supplier offers selected", selectedOffers, now));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m07/purchase-orders/{orderIdNew}",
            new { order.PurchaseOrderId, order.Number, order.Status, order.Version });
    }

    private sealed record PurchaseOfferSelection(Guid OfferId, long Version, Guid ProductId,
        decimal AgreedRate, decimal SelectedRate, string? OverrideReason, decimal SourceRate = 0,
        string? PurchaseUnitCode = null, decimal BaseUnitsPerPurchaseUnit = 1, JsonElement? CommercialTerms = null);

    private static bool OfferIsCurrent(M07SupplierOffer offer, DateOnly date) =>
        offer.Active && offer.Availability == "Confirmed" && offer.EffectiveFrom <= date &&
        (offer.EffectiveTo is null || offer.EffectiveTo >= date);

    private async Task<bool> SelectedOffersStillCurrent(M07PurchaseOrder order, CancellationToken ct)
    {
        var snapshot = await db.Set<M07Activity>().AsNoTracking().Where(x => x.EntityType == "PurchaseOrder" &&
                x.EntityId == order.PurchaseOrderId && x.Action == "Supplier offers selected")
            .Select(x => x.DetailJson).SingleOrDefaultAsync(ct);
        if (snapshot is null) return true;
        var selections = JsonSerializer.Deserialize<PurchaseOfferSelection[]>(snapshot, Json) ?? [];
        var ids = selections.Select(x => x.OfferId).Distinct().ToArray();
        var offers = await db.Set<M07SupplierOffer>().AsNoTracking().Where(x => ids.Contains(x.OfferId) &&
            x.BranchId == order.BranchId && x.SupplierPartyId == order.SupplierPartyId).ToDictionaryAsync(x => x.OfferId, ct);
        var site = order.SiteId.HasValue ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.SiteId == order.SiteId && x.Status == "Active" && (x.BranchId == null || x.BranchId == order.BranchId), ct) : null;
        foreach (var selection in selections)
        {
            if (!offers.TryGetValue(selection.OfferId, out var offer) || offer.Version != selection.Version ||
                !OfferIsCurrent(offer, order.ExpectedDate ?? order.OrderDate) ||
                !SupplierOfferComparison.CoversArea(offer.ServiceArea, site?.City, site?.StateCode) ||
                offer.PlantId is { } plantId && !await db.Set<M03Plant>().AnyAsync(x => x.PlantId == plantId && x.IsActive &&
                    x.SupplierPartyId == order.SupplierPartyId && (x.BranchId == null || x.BranchId == order.BranchId), ct))
                return false;
            if (selection.PurchaseUnitCode is { } unit)
            {
                var product = await db.Set<M03Product>().AsNoTracking().SingleOrDefaultAsync(x => x.ProductId == selection.ProductId && x.IsActive, ct);
                if (product is null) return false;
                var conversions = await SupplierOfferUnits.Read(db, [unit, product.BaseUnitCode], ct);
                if (SupplierOfferUnits.Factor(unit, product.BaseUnitCode, conversions) != selection.BaseUnitsPerPurchaseUnit)
                    return false;
            }
        }
        return selections.Length > 0;
    }

    public async Task<ApplicationResult> RequestPurchaseOrderApprovalAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().SingleOrDefaultAsync(
            x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null || !await access.CanAccess("M07", actorUserId,
                "m07.purchase_orders.submit", order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (order.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The purchase order changed. Reload and retry.", order.Version });
        if (order.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "Only a draft purchase order can be submitted." });
        if (!await SelectedOffersStillCurrent(order, ct))
            return ApplicationResult.Conflict(new { detail = "A selected supplier offer changed. Reconfirm supplier terms before submitting." });
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            order.PurchaseOrderId, order.Number, order.SupplierPartyId, order.Total,
            order.PaymentTermsSnapshot, order.DeliveryTermsSnapshot, order.SiteId, order.ExpectedDate,
            charges = await db.Set<M07PurchaseOrderCharge>().AsNoTracking()
                .Where(x => x.PurchaseOrderId == purchaseOrderId)
                .Select(x => new { x.Description, x.Amount, x.GstPercent, x.TaxAmount, x.Total }).ToListAsync(ct),
            lines = await db.Set<M07PurchaseOrderLine>().AsNoTracking()
                .Where(x => x.PurchaseOrderId == purchaseOrderId)
                .Select(x => new { x.ProductId, x.ProductNameSnapshot, x.OrderedQuantity, x.Rate, x.Total })
                .ToListAsync(ct)
        }, Json);
        var approvalId = await approvals.Submit(new ApprovalSubmission(
            "M07PurchaseOrder", order.PurchaseOrderId, order.BranchId, null, actorUserId,
            order.Total, null, null, null, snapshot), ct);
        if (approvalId is null)
            return ApplicationResult.Conflict(new { detail = "No matching M02 purchase-order approval rule is configured." });
        M07Rules.RequirePurchaseOrderTransition(order.Status, "Pending approval");
        order.Status = "Pending approval";
        order.ApprovalRequestId = approvalId;
        order.ApprovalSnapshotJson = snapshot.GetRawText();
        order.UpdatedAt = DateTimeOffset.UtcNow;
        order.Version++;
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", purchaseOrderId,
            "Approval requested", new { approvalId, request.Reason }, order.UpdatedAt));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Accepted($"/api/v1/m02/approvals/{approvalId}",
            new { order.PurchaseOrderId, order.Number, order.Status, order.ApprovalRequestId, order.Version });
    }

    public async Task<ApplicationResult> ReleasePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().SingleOrDefaultAsync(
            x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null || !await access.CanAccess("M07", actorUserId,
                "m07.purchase_orders.approve", order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (order.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The purchase order changed. Reload and retry.", order.Version });
        var approval = order.ApprovalRequestId is { } approvalId
            ? await db.Set<M02ApprovalRequest>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.RequestId == approvalId, ct)
            : null;
        if (order.Status != "Pending approval" || approval?.Status != "Approved")
            return ApplicationResult.Conflict(new { detail = "An approved M02 purchase-order request is required before release." });
        if (!await SelectedOffersStillCurrent(order, ct))
            return ApplicationResult.Conflict(new { detail = "A selected supplier offer changed. Obtain approval for the updated supplier terms before release." });
        M07Rules.RequirePurchaseOrderTransition(order.Status, "Approved");
        order.Status = "Approved";
        order.UpdatedAt = DateTimeOffset.UtcNow;
        order.Version++;
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", purchaseOrderId,
            "Approved and released", new { approval.RequestId }, order.UpdatedAt));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { order.PurchaseOrderId, order.Number, order.Status, order.Version });
    }

    public async Task<ApplicationResult> RecordSupplierAcknowledgementAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().SingleOrDefaultAsync(
            x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null || !await access.CanAccess("M07", actorUserId,
                "m07.purchase_orders.send", order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (order.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The purchase order changed. Reload and retry.", order.Version });
        var acknowledgement = EmptyToNull(request.Reason);
        if (acknowledgement?.Length > 1000)
            throw new ValidationException("Use at most 1,000 characters for the supplier acknowledgement.");
        if (order.Status == "Approved")
        {
            M07Rules.RequirePurchaseOrderTransition(order.Status, "Sent");
            order.Status = "Sent";
        }
        else if (order.Status is not ("Sent" or "Partially received") || acknowledgement is null)
            return ApplicationResult.Conflict(new { detail = "Record dispatch on an approved purchase order or add acknowledgement to an open sent order." });
        order.UpdatedAt = DateTimeOffset.UtcNow;
        order.Version++;
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", purchaseOrderId,
            acknowledgement is null ? "Supplier dispatch recorded" : "Supplier acknowledgement recorded", new
            {
                communicationState = "External delivery provider not connected",
                acknowledgement
            }, order.UpdatedAt));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new
        {
            order.PurchaseOrderId, order.Number, order.Status, order.Version,
            communicationState = acknowledgement is null
                ? "Supplier dispatch recorded."
                : "Supplier acknowledgement recorded."
        });
    }

    public Task<ApplicationResult> CancelPurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct) =>
        ChangePurchaseOrderStatusAsync(actorUserId, tenantId, purchaseOrderId, request, "Cancelled", "m07.purchase_orders.cancel", ct);

    public Task<ApplicationResult> ClosePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct) =>
        ChangePurchaseOrderStatusAsync(actorUserId, tenantId, purchaseOrderId, request, "Closed", "m07.purchase_orders.close", ct);

    public async Task<ApplicationResult> UpdateReceiptTolerancesAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, M07ReceiptToleranceWrite request, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().SingleAsync(ct);
        if (tenant.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant settings changed. Reload before updating receipt tolerances." });
        var setup = TenantSetupJson.Decode(tenant);
        var before = new
        {
            steelPercent = setup.M07SteelOverReceiptTolerancePercent,
            cementPercent = setup.M07CementOverReceiptTolerancePercent
        };
        setup.M07SteelOverReceiptTolerancePercent = request.SteelPercent;
        setup.M07CementOverReceiptTolerancePercent = request.CementPercent;
        tenant.Configuration = TenantSetupJson.Encode(setup);
        tenant.Version++;
        var after = new
        {
            steelPercent = setup.M07SteelOverReceiptTolerancePercent,
            cementPercent = setup.M07CementOverReceiptTolerancePercent
        };
        db.Add(new M02AuditEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(),
            ActorUserId = actorUserId, ActorSubject = actorSubject,
            Action = "M07 goods-receipt tolerances updated", EntityType = "Tenant",
            EntityId = tenantId,
            Before = JsonSerializer.Serialize(before, Json), After = JsonSerializer.Serialize(after, Json),
            At = DateTimeOffset.UtcNow
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Tenant settings changed concurrently. Reload and retry." });
        }
        return ApplicationResult.Ok(new { version = tenant.Version, after.steelPercent, after.cementPercent });
    }

    public async Task<ApplicationResult> CreateGoodsReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07GoodsReceiptWrite request, CancellationToken ct)
    {
        var duplicate = await db.Set<M07GoodsReceipt>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey.Trim(), ct);
        if (duplicate is not null)
        {
            if (duplicate.PurchaseOrderId != purchaseOrderId || duplicate.DirectSiteTripId != request.DirectSite?.TripId ||
                !await access.CanAccess("M07", actorUserId, "m07.goods_receipts.view",
                    duplicate.BranchId, null, duplicate.ReceivedByUserId, ct, write: false))
                return ApplicationResult.Conflict(new { detail = "The idempotency key was already used for a different goods receipt." });
            if (request.DirectSite is { } replay)
            {
                var initial = await db.Set<M07GoodsReceiptLine>().AsNoTracking().Where(x => x.GoodsReceiptId == duplicate.GoodsReceiptId)
                    .Select(x => new { x.PurchaseOrderLineId, x.ReceivedQuantity, x.DamagedQuantity, x.ShortQuantity }).SingleAsync(ct);
                if (request.Lines is not [var line] || duplicate.SupplierDeliveryReferenceKey != ReceiptReferenceKey(replay.SupplierDeliveryReference) ||
                    initial.PurchaseOrderLineId != line.PurchaseOrderLineId || initial.ReceivedQuantity != line.ReceivedQuantity ||
                    initial.DamagedQuantity != line.DamagedQuantity || initial.ShortQuantity != line.ShortQuantity || duplicate.ReceiptDate != request.ReceiptDate)
                    return ApplicationResult.Conflict(new { detail = "The idempotency key was already used with different supplier receipt details." });
            }
            return ApplicationResult.Ok(new { duplicate.GoodsReceiptId, duplicate.Number, duplicate.Status, duplicate.Version, duplicate = true });
        }
        var order = await db.Set<M07PurchaseOrder>().SingleOrDefaultAsync(
            x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null || !await access.CanAccess("M07", actorUserId,
                "m07.goods_receipts.create", order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (order.Status is not ("Approved" or "Sent" or "Partially received"))
            return ApplicationResult.Conflict(new { detail = "Only an approved, sent or partially received PO can receive goods." });
        var orderLines = await db.Set<M07PurchaseOrderLine>().Where(x =>
            x.PurchaseOrderId == purchaseOrderId).ToDictionaryAsync(x => x.PurchaseOrderLineId, ct);
        if (request.Lines.Any(x => !orderLines.ContainsKey(x.PurchaseOrderLineId)))
            throw new ValidationException("Every goods receipt line must match a line on the purchase order.");
        var receiptId = Guid.NewGuid();
        var branchId = order.BranchId ?? throw new ValidationException("A branch is required for goods receipt numbering.");
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        _ = setup.Branches.SingleOrDefault(x => x.Id == branchId)
            ?? throw new ValidationException("The purchase order branch is not configured.");
        await using var transaction = request.DirectSite is null
            ? null : await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (request.DirectSite is { } direct)
        {
            if (!await MayReceiveAtSite(actorUserId, order, ct)) return ApplicationResult.Forbid();
            var load = await FindUnreceivedLoad(order, direct.TripId, actorUserId, ct);
            if (load is null || request.Lines is not [var line] || line.PurchaseOrderLineId != load.PurchaseOrderLineId ||
                line.ReceivedQuantity > load.LoadedQuantity || request.ReceiptDate < SiteReceiptDate(load.ArrivedAt, setup.TimeZone))
                return ApplicationResult.Conflict(new { detail = "Choose the matching arrived load and record its supplier receipt quantity and date." });
        }
        var now = DateTimeOffset.UtcNow;
        var receipt = new M07GoodsReceipt
        {
            TenantId = tenantId, GoodsReceiptId = receiptId,
            Number = await AllocateNumber(tenantId, branchId, "GoodsReceipt",
                request.ReceiptDate, branchId, "GoodsReceipt", setup, ct),
            ReceiptDate = request.ReceiptDate, BranchId = branchId,
            PurchaseOrderId = purchaseOrderId, SupplierPartyId = order.SupplierPartyId,
            SiteId = order.SiteId, Status = "Draft",
            DirectSiteTripId = request.DirectSite?.TripId,
            SupplierDeliveryReference = request.DirectSite?.SupplierDeliveryReference?.Trim(),
            SupplierDeliveryReferenceKey = request.DirectSite is { } source ? ReceiptReferenceKey(source.SupplierDeliveryReference) : null,
            VehicleNumber = EmptyToNull(request.VehicleNumber),
            DriverName = EmptyToNull(request.DriverName),
            WeighbridgeSlipNumber = EmptyToNull(request.WeighbridgeSlipNumber),
            GrossWeight = request.GrossWeight, TareWeight = request.TareWeight,
            NetWeight = request.GrossWeight is { } gross && request.TareWeight is { } tare ? gross - tare : null,
            AttachmentReference = EmptyToNull(request.AttachmentReference),
            Remarks = request.Remarks?.Trim() ?? "", ReceivedByUserId = actorUserId,
            IdempotencyKey = request.IdempotencyKey.Trim(), CreatedAt = now
        };
        if (receipt.NetWeight is < 0)
            throw new ValidationException("Tare weight cannot exceed gross weight.");
        var lines = request.Lines.Select(x => new M07GoodsReceiptLine
        {
            TenantId = tenantId, GoodsReceiptLineId = Guid.NewGuid(),
            GoodsReceiptId = receiptId, PurchaseOrderLineId = x.PurchaseOrderLineId,
            ReceivedQuantity = x.ReceivedQuantity, DamagedQuantity = x.DamagedQuantity,
            ShortQuantity = x.ShortQuantity, ExceptionReason = EmptyToNull(x.ExceptionReason),
            LotOrHeatNumber = EmptyToNull(x.LotOrHeatNumber),
            ManufacturerName = EmptyToNull(x.ManufacturerName), MtcReference = EmptyToNull(x.MtcReference)
        }).ToList();
        db.Add(receipt);
        db.AddRange(lines);
        db.Add(Activity(tenantId, actorUserId, "GoodsReceipt", receiptId, "Draft created",
            new { receipt.Number, receipt.PurchaseOrderId, receipt.DirectSiteTripId, receipt.SupplierDeliveryReference, lineCount = lines.Count }, now));
        try
        {
            await db.SaveChangesAsync(ct);
            if (transaction is not null) await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException error) when (request.DirectSite is not null && error.InnerException is PostgresException pg && IsPostingConflict(pg))
        {
            return ApplicationResult.Conflict(new { detail = "That supplier delivery or reference already has a receipt, or changed concurrently." });
        }
        catch (PostgresException error) when (request.DirectSite is not null && IsPostingConflict(error))
        {
            return ApplicationResult.Conflict(new { detail = "That supplier delivery or reference already has a receipt, or changed concurrently." });
        }
        return ApplicationResult.Created($"/api/v1/m07/goods-receipts/{receiptId}",
            new { receipt.GoodsReceiptId, receipt.Number, receipt.Status, receipt.Version });
    }

    public async Task<ApplicationResult> PostGoodsReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid goodsReceiptId, M07VersionWrite request, CancellationToken ct)
    {
        var receipt = await db.Set<M07GoodsReceipt>().SingleOrDefaultAsync(
            x => x.GoodsReceiptId == goodsReceiptId, ct);
        if (receipt is null || !await access.CanAccess("M07", actorUserId,
                "m07.goods_receipts.post", receipt.BranchId, null, receipt.ReceivedByUserId, ct))
            return ApplicationResult.NotFound();
        if (receipt.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The goods receipt changed. Reload and retry.", receipt.Version });
        if (receipt.Status is not ("Draft" or "Pending approval"))
            return ApplicationResult.Conflict(new { detail = "Only a draft or approved-pending goods receipt can be posted." });
        if (receipt.Status == "Pending approval")
        {
            var approval = receipt.ApprovalRequestId is { } approvalRequestId
                ? await db.Set<M02ApprovalRequest>().AsNoTracking()
                    .SingleOrDefaultAsync(x => x.RequestId == approvalRequestId, ct)
                : null;
            if (approval?.Status != "Approved")
                return ApplicationResult.Conflict(new { detail = "Over-receipt approval has not been granted." });
        }
        var order = await db.Set<M07PurchaseOrder>().SingleAsync(
            x => x.PurchaseOrderId == receipt.PurchaseOrderId, ct);
        if (order.Status is not ("Approved" or "Sent" or "Partially received" or "Received"))
            return ApplicationResult.Conflict(new { detail = "The purchase order no longer permits goods receipts." });
        var orderLines = await db.Set<M07PurchaseOrderLine>().Where(x =>
            x.PurchaseOrderId == order.PurchaseOrderId).ToDictionaryAsync(x => x.PurchaseOrderLineId, ct);
        var receiptLines = await db.Set<M07GoodsReceiptLine>().Where(x =>
            x.GoodsReceiptId == goodsReceiptId).ToListAsync(ct);
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        if (receipt.DirectSiteTripId is { } directTripId)
        {
            if (!await MayReceiveAtSite(actorUserId, order, ct)) return ApplicationResult.Forbid();
            var load = await FindUnreceivedLoad(order, directTripId, actorUserId, ct, receipt.GoodsReceiptId);
            if (load is null || receiptLines is not [var line] || line.PurchaseOrderLineId != load.PurchaseOrderLineId ||
                line.ReceivedQuantity > load.LoadedQuantity || receipt.ReceiptDate < SiteReceiptDate(load.ArrivedAt, setup.TimeZone))
                return ApplicationResult.Conflict(new { detail = "The linked supplier load no longer supports this direct-site receipt." });
        }
        var waitingForApproval = false;
        foreach (var line in receiptLines)
        {
            var purchaseLine = orderLines[line.PurchaseOrderLineId];
            var category = purchaseLine.ProductCategorySnapshot;
            var tolerance = category.Contains("steel", StringComparison.OrdinalIgnoreCase) ||
                            category.Contains("rebar", StringComparison.OrdinalIgnoreCase)
                ? setup.M07SteelOverReceiptTolerancePercent
                : category.Contains("cement", StringComparison.OrdinalIgnoreCase)
                    ? setup.M07CementOverReceiptTolerancePercent
                    : 0m;
            if (purchaseLine.Traceable &&
                (string.IsNullOrWhiteSpace(line.LotOrHeatNumber) ||
                 string.IsNullOrWhiteSpace(line.MtcReference)))
                throw new ValidationException("Traceable products require lot/heat and MTC references on the GRN.");
            if ((line.DamagedQuantity > 0 || line.ShortQuantity > 0) &&
                string.IsNullOrWhiteSpace(line.ExceptionReason))
                throw new ValidationException("Shortages and damage require a reason.");
            if (line.DamagedQuantity + line.ShortQuantity > line.ReceivedQuantity)
                throw new ValidationException("Damaged and short quantity cannot exceed the received quantity.");
            try
            {
                M07Rules.ValidateReceiptQuantity(purchaseLine.OrderedQuantity,
                    purchaseLine.ReceivedQuantity, line.ReceivedQuantity, tolerance);
            }
            catch (InvalidOperationException)
            {
                waitingForApproval = true;
            }
        }
        if (waitingForApproval && receipt.Status != "Pending approval")
        {
            var snapshot = JsonSerializer.SerializeToElement(new
            {
                receipt.GoodsReceiptId, receipt.Number, order.PurchaseOrderId,
                lines = receiptLines.Select(x => new { x.PurchaseOrderLineId, x.ReceivedQuantity, x.LotOrHeatNumber })
            }, Json);
            var approvalId = await approvals.Submit(new ApprovalSubmission(
                "M07GoodsReceipt", receipt.GoodsReceiptId, receipt.BranchId, null,
                actorUserId, 0m, null, null, null, snapshot), ct);
            if (approvalId is null)
                return ApplicationResult.Conflict(new { detail = "Over-receipt requires a matching M02 goods-receipt approval rule." });
            receipt.ApprovalRequestId = approvalId;
            receipt.Status = "Pending approval";
            receipt.Version++;
            await db.SaveChangesAsync(ct);
            return ApplicationResult.Accepted($"/api/v1/m02/approvals/{approvalId}",
                new { receipt.GoodsReceiptId, receipt.Number, receipt.Status, receipt.ApprovalRequestId });
        }
        foreach (var line in receiptLines)
            orderLines[line.PurchaseOrderLineId].ReceivedQuantity += line.ReceivedQuantity;
        var allReceived = orderLines.Values.All(x => x.ReceivedQuantity >= x.OrderedQuantity);
        var anyReceived = orderLines.Values.Any(x => x.ReceivedQuantity > 0);
        var nextStatus = allReceived ? "Received" : anyReceived ? "Partially received" : order.Status;
        if (nextStatus != order.Status)
            M07Rules.RequirePurchaseOrderTransition(order.Status, nextStatus);
        order.Status = nextStatus;
        order.Version++;
        order.UpdatedAt = DateTimeOffset.UtcNow;
        receipt.Status = "Posted";
        receipt.PostedAt = order.UpdatedAt;
        receipt.Version++;
        db.Add(Activity(tenantId, actorUserId, "GoodsReceipt", goodsReceiptId, "Posted",
            new { receipt.Number, receipt.PurchaseOrderId, receipt.DirectSiteTripId, receipt.SupplierDeliveryReference, quantityOnly = true }, receipt.PostedAt.Value));
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", order.PurchaseOrderId,
            "Receipt quantities updated", new { receipt.GoodsReceiptId, order.Status }, receipt.PostedAt.Value));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The purchase order or GRN changed concurrently. Reload and retry." });
        }
        return ApplicationResult.Ok(new
        {
            receipt.GoodsReceiptId, receipt.Number, receipt.Status,
            order.PurchaseOrderId, purchaseOrderStatus = order.Status, order.Version,
            accountingState = "No accounting entry; BR-M07-09 reserves accounting for supplier invoice posting."
        });
    }

    private async Task<ApplicationResult> ChangePurchaseOrderStatusAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request,
        string target, string permission, CancellationToken ct)
    {
        var order = await db.Set<M07PurchaseOrder>().SingleOrDefaultAsync(
            x => x.PurchaseOrderId == purchaseOrderId, ct);
        if (order is null || !await access.CanAccess("M07", actorUserId,
                permission, order.BranchId, null, order.CreatedByUserId, ct))
            return ApplicationResult.NotFound();
        if (order.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The purchase order changed. Reload and retry.", order.Version });
        if (target == "Cancelled" &&
            await db.Set<M07GoodsReceipt>().AnyAsync(x =>
                x.PurchaseOrderId == purchaseOrderId && x.Status == "Posted", ct))
            return ApplicationResult.Conflict(new { detail = "A purchase order with posted receipts cannot be cancelled; close its unreceived balance instead." });
        if (target == "Closed" && order.Status is not ("Partially received" or "Received"))
            return ApplicationResult.Conflict(new { detail = "Only an order with receipt activity can be closed." });
        try { M07Rules.RequirePurchaseOrderTransition(order.Status, target); }
        catch (InvalidOperationException ex) { return ApplicationResult.Conflict(new { detail = ex.Message }); }
        order.Status = target;
        order.ClosureReason = request.Reason!.Trim();
        order.UpdatedAt = DateTimeOffset.UtcNow;
        order.Version++;
        db.Add(Activity(tenantId, actorUserId, "PurchaseOrder", purchaseOrderId,
            target, new { request.Reason }, order.UpdatedAt));
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The purchase order changed concurrently. Reload and retry." });
        }
        return ApplicationResult.Ok(new { order.PurchaseOrderId, order.Number, order.Status, order.Version });
    }

    private async Task<(decimal Rate, string Snapshot)> ResolvePurchaseTax(
        M03Product product, M03Party supplier, Branch branch, DateOnly date, CancellationToken ct)
    {
        var rate = await db.Set<M03TaxRate>().AsNoTracking()
            .Where(x => x.HsnCode == product.HsnCode && x.IsActive && x.IsApproved &&
                        x.EffectiveFrom <= date && (x.EffectiveTo == null || x.EffectiveTo >= date))
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefaultAsync(ct)
            ?? throw new ValidationException(
                $"No approved M03 tax rate exists for HSN {product.HsnCode} on {date:yyyy-MM-dd}.");
        return (rate.RatePercent, JsonSerializer.Serialize(new
        {
            rate.TaxRateId, rate.HsnCode, rate.RatePercent, rate.EffectiveFrom,
            rate.EffectiveTo, rate.Reason, source = "M03 effective-dated tax master",
            supplierGstin = supplier.Gstin, supplierState = supplier.StateCode,
            buyerBranchGstin = branch.Gstin,
            taxSplitState = "Determine from supplier invoice place-of-supply evidence"
        }, Json));
    }

    private async Task<string> AllocateNumber(
        Guid tenantId, Guid branchId, string documentCode,
        DateOnly date, Guid branchKey, string document, Setup setup, CancellationToken ct)
    {
        var startMonth = setup.StartMonth ?? 4;
        var year = date.Year - (date.Month < startMonth ? 1 : 0);
        var series = setup.Series.SingleOrDefault(x =>
            x.BranchId == branchKey && x.Document.Equals(document, StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException(
                $"Configure a {document} numbering series for this branch before use.");
        var sequences = await db.Database.SqlQuery<long>($"""
            INSERT INTO m07_number_counter
                ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
            VALUES ({tenantId}, {branchId}, {documentCode}, {year}, 2)
            ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
            DO UPDATE SET "NextNumber" = m07_number_counter."NextNumber" + 1
            RETURNING "NextNumber" - 1 AS "Value"
            """).ToListAsync(ct);
        return SetupRules.Number(series, startMonth, date, sequences.Single());
    }

    private static M07Activity Activity(
        Guid tenantId, Guid actorId, string entityType, Guid entityId,
        string action, object detail, DateTimeOffset at) =>
        new()
        {
            TenantId = tenantId, ActivityId = Guid.NewGuid(), EntityType = entityType,
            EntityId = entityId, ActorUserId = actorId, Action = action,
            DetailJson = JsonSerializer.Serialize(detail, Json), At = at
        };

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
