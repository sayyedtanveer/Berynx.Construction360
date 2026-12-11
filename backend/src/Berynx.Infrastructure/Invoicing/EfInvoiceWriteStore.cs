using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.Invoicing;
using Berynx.Domain.Accounting;
using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Domain.SalesOrders;
using Berynx.Domain.Tenancy;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Invoicing;

public sealed class EfInvoiceWriteStore(
    BerynxDbContext db,
    IM12PostingEngine posting) : IInvoiceWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> CreateDraftAsync(
        Guid actorUserId, Guid tenantId, M10CreateDraftRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var prior = await db.Set<M10Invoice>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == prior.BranchId))
                return ApplicationResult.Forbid();
            var priorChallans = await db.Set<M10InvoiceChallan>().AsNoTracking()
                .Where(x => x.InvoiceId == prior.InvoiceId).Select(x => x.ChallanId).ToArrayAsync(ct);
            if (prior.InvoiceDate != request.InvoiceDate ||
                !priorChallans.Order().SequenceEqual(request.ChallanIds.Order()))
                return ApplicationResult.Conflict(new { detail = "Idempotency key was already used with a different draft request." });
            return ApplicationResult.Created($"/api/v1/m10/invoices/{prior.InvoiceId}", new
            {
                prior.InvoiceId, prior.Status, prior.TaxTreatment, prior.TaxableAmount,
                prior.CgstAmount, prior.SgstAmount, prior.IgstAmount,
                prior.RoundOffAmount, prior.TotalAmount, duplicate = true
            });
        }

        var challans = await db.Set<M09DeliveryChallan>()
            .Where(x => request.ChallanIds.Contains(x.ChallanId)).ToListAsync(ct);
        if (challans.Count != request.ChallanIds.Length)
            return ApplicationResult.NotFound(new { detail = "One or more selected challans do not exist in this tenant." });
        if (!scopes.Any(x => x.ScopeType == "All") &&
            challans.Any(x => !scopes.Any(s => s.ScopeType == "Branch" && s.ScopeId == x.BranchId)))
            return ApplicationResult.Forbid();
        if (challans.Any(x => x.Status != "Delivered" || x.EvidenceState != "Verified"))
            return ApplicationResult.Conflict(new
            {
                detail = "Only receiver-verified Delivered challans can be invoiced. Receiver evidence must be approved by an authorized M08 reviewer.",
                unverifiedChallanIds = challans.Where(x => x.Status != "Delivered" || x.EvidenceState != "Verified")
                    .Select(x => x.ChallanId)
            });
        if (challans.GroupBy(x => new { x.BranchId, x.CustomerPartyId, x.SiteId }).Count() != 1)
            throw new ValidationException("An invoice must use one branch, customer and delivery site.");
        if (challans.Any(x => x.InvoiceId is not null) ||
            await db.Set<M10InvoiceChallan>().AnyAsync(x =>
                request.ChallanIds.Contains(x.ChallanId) && x.ReleasedAt == null, ct))
            return ApplicationResult.Conflict(new { detail = "A selected challan is already reserved by an invoice draft." });

        var tripIds = challans.Select(x => x.TripId).ToArray();
        var trips = await db.Set<M08Trip>().AsNoTracking().Where(x => tripIds.Contains(x.TripId)).ToListAsync(ct);
        if (trips.Count != tripIds.Distinct().Count() || challans.Any(challan => !trips.Any(trip => trip.TripId == challan.TripId && M10Rules.IsInvoiceEligible(challan, trip))))
            return ApplicationResult.Conflict(new { detail = "M08 delivery facts do not show a completed receiver-verified delivery." });

        var first = challans[0];
        var orderIds = challans.Select(x => x.SalesOrderId).Distinct().ToArray();
        var orderLineIds = challans.Select(x => x.SalesOrderLineId).Distinct().ToArray();
        var orders = await db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => orderIds.Contains(x.SalesOrderId)).ToDictionaryAsync(x => x.SalesOrderId, ct);
        var orderLines = await db.Set<M06SalesOrderLine>().AsNoTracking()
            .Where(x => orderLineIds.Contains(x.LineId)).ToDictionaryAsync(x => x.LineId, ct);
        if (challans.Any(c => !orders.ContainsKey(c.SalesOrderId) || !orderLines.ContainsKey(c.SalesOrderLineId)))
            return ApplicationResult.Conflict(new { detail = "A source sales-order line is missing; invoice draft was not created." });

        var site = first.SiteId is { } siteId
            ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(x => x.SiteId == siteId, ct)
            : null;
        if (site is null)
            return ApplicationResult.Conflict(new { detail = "A delivery-site state is required to determine place of supply." });
        var tenantRow = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenantRow);
        var branch = setup.Branches.SingleOrDefault(x => x.Id == first.BranchId);
        if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
            return ApplicationResult.Conflict(new { detail = "Configure the branch GSTIN before generating an invoice draft." });

        var placeOfSupply = site.StateCode;
        string? posOverrideReason = null;
        if (!string.IsNullOrWhiteSpace(request.PlaceOfSupplyStateCodeOverride) &&
            !string.Equals(request.PlaceOfSupplyStateCodeOverride.Trim(), site.StateCode, StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(request.PlaceOfSupplyOverrideReason) ||
                request.PlaceOfSupplyOverrideReason.Trim().Length > 1000)
                return ApplicationResult.Conflict(new { detail = "A reason of 1–1000 characters is required when overriding place of supply." });
            placeOfSupply = request.PlaceOfSupplyStateCodeOverride.Trim().ToUpperInvariant();
            posOverrideReason = request.PlaceOfSupplyOverrideReason.Trim();
        }
        string taxTreatment;
        try
        {
            taxTreatment = M10Rules.TaxTreatment(placeOfSupply, branch.Gstin[..2]);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        var customer = await db.Set<M03Party>().AsNoTracking()
            .SingleAsync(x => x.PartyId == first.CustomerPartyId, ct);
        string billingMode;
        try
        {
            billingMode = M10Rules.ResolveBillingMode(
                customer.BillingMode, request.BillingModeOverride, request.BillingModeOverrideReason);
            M10Rules.ValidateBillingGrouping(billingMode,
                challans.Select(x => (x.SalesOrderId, x.ChallanDate)).ToArray());
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        var invoiceId = Guid.NewGuid();
        var invoice = new M10Invoice
        {
            TenantId = tenantId,
            InvoiceId = invoiceId,
            BranchId = first.BranchId,
            CustomerPartyId = first.CustomerPartyId,
            SiteId = first.SiteId,
            InvoiceDate = request.InvoiceDate,
            IdempotencyKey = request.IdempotencyKey,
            Status = "Draft",
            InvoiceType = M10Rules.InvoiceType(branch.GstRegistrationType),
            TaxTreatment = branch.GstRegistrationType == "Composition" ? "Bill of supply" : taxTreatment,
            BillingModeSnapshot = billingMode,
            PlaceOfSupplyStateCode = placeOfSupply,
            PlaceOfSupplyOverrideReason = posOverrideReason,
            CustomerNameSnapshot = customer.TradeName ?? customer.LegalName,
            CustomerGstinSnapshot = customer.Gstin ?? "",
            BranchGstinSnapshot = branch.Gstin,
            Notes = request.Notes?.Trim() ?? "",
            EInvoiceStatus = "Not prepared",
            PostingSnapshotJson = "{}",
            CreatedByUserId = actorUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        var productIds = orderLines.Values.Select(x => x.ProductId).Distinct().ToArray();
        var products = await db.Set<M03Product>().AsNoTracking()
            .Where(x => productIds.Contains(x.ProductId)).ToDictionaryAsync(x => x.ProductId, ct);
        foreach (var group in challans.GroupBy(x => x.SalesOrderLineId))
        {
            var sourceLine = orderLines[group.Key];
            var totalQuantity = group.Sum(x => x.DeliveredQuantity);
            M10Rules.ValidateDeliveredQuantity(sourceLine.DeliveredQuantity, sourceLine.InvoicedQuantity, totalQuantity);
            var taxable = sourceLine.OrderedQuantity > 0
                ? decimal.Round(totalQuantity * sourceLine.TaxableAmount / sourceLine.OrderedQuantity, 2, MidpointRounding.AwayFromZero)
                : 0m;
            var tax = branch.GstRegistrationType == "Composition" ? 0m : decimal.Round(taxable * sourceLine.GstPercent / 100m, 2, MidpointRounding.AwayFromZero);
            var cgst = taxTreatment == "IGST" ? 0m : decimal.Round(tax / 2m, 2, MidpointRounding.AwayFromZero);
            var sgst = taxTreatment == "IGST" ? 0m : tax - cgst;
            var igst = taxTreatment == "IGST" ? tax : 0m;
            var product = products[sourceLine.ProductId];
            db.Add(new M10InvoiceLine
            {
                TenantId = tenantId,
                InvoiceLineId = Guid.NewGuid(),
                InvoiceId = invoiceId,
                SalesOrderId = group.First().SalesOrderId,
                SalesOrderLineId = sourceLine.LineId,
                ProductId = sourceLine.ProductId,
                ProductNameSnapshot = sourceLine.ProductNameSnapshot,
                HsnCodeSnapshot = product.HsnCode,
                UnitCodeSnapshot = sourceLine.UnitCode,
                ChallanReferencesJson = JsonSerializer.Serialize(group.Select(x => x.Number), Json),
                Quantity = totalQuantity,
                Rate = sourceLine.Rate,
                TaxableAmount = taxable,
                TaxPercent = sourceLine.GstPercent,
                CgstAmount = cgst,
                SgstAmount = sgst,
                IgstAmount = igst,
                TotalAmount = taxable + tax,
                TaxSnapshotJson = JsonSerializer.Serialize(new
                {
                    sourceLine.GstPercent, taxTreatment,
                    source = "Frozen M06 order-line rate and tax snapshot"
                }, Json)
            });
            invoice.TaxableAmount += taxable;
            invoice.CgstAmount += cgst;
            invoice.SgstAmount += sgst;
            invoice.IgstAmount += igst;
        }

        var chargeTypes = await db.Set<M03ChargeType>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var requestedCharges = (request.Charges ?? []).ToList();
        var effectiveCharges = new List<M10DraftChargeInput>(requestedCharges);
        foreach (var trip in trips)
        {
            if (trip.WaitingCharge > 0 && !requestedCharges.Any(c =>
                    c.SourceTripId == trip.TripId &&
                    string.Equals(c.ChargeCode, "WAITING", StringComparison.OrdinalIgnoreCase)))
            {
                var ctType = chargeTypes.FirstOrDefault(x => x.Code.Equals("WAITING", StringComparison.OrdinalIgnoreCase));
                effectiveCharges.Add(new M10DraftChargeInput(
                    trip.TripId, ctType?.ChargeTypeId, "WAITING",
                    $"Waiting charge ({trip.Number})", ctType?.HsnCode,
                    trip.WaitingCharge, ctType?.DefaultTaxRatePercent));
            }
            if (trip.PartLoadCharge > 0 && !requestedCharges.Any(c =>
                    c.SourceTripId == trip.TripId &&
                    string.Equals(c.ChargeCode, "PART_LOAD", StringComparison.OrdinalIgnoreCase)))
            {
                var ctType = chargeTypes.FirstOrDefault(x => x.Code.Equals("PART_LOAD", StringComparison.OrdinalIgnoreCase));
                effectiveCharges.Add(new M10DraftChargeInput(
                    trip.TripId, ctType?.ChargeTypeId, "PART_LOAD",
                    $"Part-load charge ({trip.Number})", ctType?.HsnCode,
                    trip.PartLoadCharge, ctType?.DefaultTaxRatePercent));
            }
        }

        foreach (var ch in effectiveCharges)
        {
            var chargeType = ch.ChargeTypeId is { } ctid
                ? chargeTypes.SingleOrDefault(x => x.ChargeTypeId == ctid)
                  ?? throw new ValidationException("Choose an active M03 charge type.")
                : chargeTypes.FirstOrDefault(x => x.Code.Equals(ch.ChargeCode, StringComparison.OrdinalIgnoreCase));
            var sacCode = ch.SacCode?.Trim() ?? chargeType?.HsnCode?.Trim() ?? "";
            var taxRate = ch.TaxPercent ?? chargeType?.DefaultTaxRatePercent;
            if (!ch.IsWaived && ch.Amount > 0 && branch.GstRegistrationType != "Composition" &&
                (string.IsNullOrWhiteSpace(sacCode) || taxRate is null))
            {
                return ApplicationResult.Conflict(new
                {
                    detail = $"Configure an M03 charge type (SAC code and GST rate) for '{ch.Description}' before generating an invoice draft."
                });
            }
            if (ch.SourceTripId is { } sourceTripId && ch.ChargeCode is "WAITING" or "PART_LOAD")
            {
                var sourceTrip = trips.SingleOrDefault(t => t.TripId == sourceTripId);
                var originalTripAmount = sourceTrip is null
                    ? 0m
                    : (ch.ChargeCode == "WAITING" ? sourceTrip.WaitingCharge : sourceTrip.PartLoadCharge);
                if (!ch.IsWaived && ch.Amount != originalTripAmount && string.IsNullOrWhiteSpace(ch.OverrideReason))
                    return ApplicationResult.Conflict(new { detail = $"An override reason is required when editing trip charge '{ch.Description}'." });
            }

            (decimal cTaxable, decimal cCgst, decimal cSgst, decimal cIgst, decimal cTotal) chargeAmounts;
            try
            {
                chargeAmounts = M10Rules.CalculateChargeAmounts(
                    ch.Amount, taxRate ?? 0m, taxTreatment, invoice.InvoiceType, ch.IsWaived, ch.WaiverReason);
            }
            catch (InvalidOperationException ex)
            {
                return ApplicationResult.Conflict(new { detail = ex.Message });
            }

            db.Add(new M10InvoiceCharge
            {
                TenantId = tenantId,
                InvoiceChargeId = Guid.NewGuid(),
                InvoiceId = invoiceId,
                SourceTripId = ch.SourceTripId,
                ChargeTypeId = chargeType?.ChargeTypeId ?? ch.ChargeTypeId,
                ChargeCode = ch.ChargeCode.Trim().ToUpperInvariant(),
                Description = ch.Description.Trim(),
                SacCode = sacCode,
                TaxableAmount = chargeAmounts.cTaxable,
                TaxPercent = taxRate ?? 0m,
                CgstAmount = chargeAmounts.cCgst,
                SgstAmount = chargeAmounts.cSgst,
                IgstAmount = chargeAmounts.cIgst,
                TotalAmount = chargeAmounts.cTotal,
                IsWaived = ch.IsWaived,
                WaiverReason = ch.WaiverReason?.Trim(),
                OverrideReason = ch.OverrideReason?.Trim(),
                TaxSnapshotJson = JsonSerializer.Serialize(new
                {
                    sacCode, taxPercent = taxRate ?? 0m, taxTreatment,
                    source = chargeType is not null ? "M03ChargeType" : "M10DraftChargeInput"
                }, Json)
            });
            invoice.ChargesTaxableAmount += chargeAmounts.cTaxable;
            invoice.TaxableAmount += chargeAmounts.cTaxable;
            invoice.CgstAmount += chargeAmounts.cCgst;
            invoice.SgstAmount += chargeAmounts.cSgst;
            invoice.IgstAmount += chargeAmounts.cIgst;
        }

        var fyStartMonth = setup.StartMonth ?? 4;
        var fyStartYear = request.InvoiceDate.Year - (request.InvoiceDate.Month < fyStartMonth ? 1 : 0);
        var fyStartDate = new DateOnly(fyStartYear, fyStartMonth, 1);
        var fyEndDate = fyStartDate.AddYears(1).AddDays(-1);
        var priorFySales = await db.Set<M10Invoice>().AsNoTracking()
            .Where(x => x.CustomerPartyId == customer.PartyId && x.Status == "Posted" &&
                        x.InvoiceDate >= fyStartDate && x.InvoiceDate <= fyEndDate)
            .SumAsync(x => x.TaxableAmount + x.CgstAmount + x.SgstAmount + x.IgstAmount, ct);
        var invoiceValueBeforeTcs = invoice.TaxableAmount + invoice.CgstAmount + invoice.SgstAmount + invoice.IgstAmount;
        (decimal TcsAmount, decimal TcsBase, bool Applied, bool Overridden, string Summary) tcsResult;
        try
        {
            tcsResult = M10Rules.CalculateTcs(
                setup.M10TcsEnabled, setup.M10TcsAnnualThreshold, setup.M10TcsRatePercent,
                customer.TcsApplicable, request.InvoiceDate, customer.TcsExemptionValidUntil,
                customer.TcsExemptionReference, priorFySales, invoiceValueBeforeTcs,
                request.TcsOverrideApply, request.TcsOverrideReason);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
        invoice.TcsAmount = tcsResult.TcsAmount;
        invoice.TcsPriorFySalesSnapshot = priorFySales;
        invoice.TcsOverridden = tcsResult.Overridden;
        invoice.TcsOverrideReason = tcsResult.Overridden ? request.TcsOverrideReason?.Trim() : null;

        var preRoundTotal = invoiceValueBeforeTcs + invoice.TcsAmount;
        invoice.RoundOffAmount = M10Rules.RoundOff(preRoundTotal);
        invoice.TotalAmount = preRoundTotal + invoice.RoundOffAmount;
        db.Add(invoice);
        db.Add(new M10InvoiceEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ActorUserId = actorUserId,
            EventType = "Draft created from delivered challans",
            DetailJson = JsonSerializer.Serialize(new
            {
                challanIds = request.ChallanIds,
                billingMode,
                billingModeOverridden = billingMode != customer.BillingMode,
                billingModeOverrideReason = billingMode != customer.BillingMode
                    ? request.BillingModeOverrideReason?.Trim() : null,
                placeOfSupplyOverrideReason = posOverrideReason,
                chargeCount = effectiveCharges.Count,
                tcsAmount = invoice.TcsAmount,
                tcsSummary = tcsResult.Summary,
                tcsOverridden = invoice.TcsOverridden
            }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        foreach (var challan in challans)
        {
            db.Add(new M10InvoiceChallan
            {
                TenantId = tenantId,
                InvoiceChallanId = Guid.NewGuid(),
                InvoiceId = invoiceId,
                ChallanId = challan.ChallanId,
                Quantity = challan.DeliveredQuantity,
                DeliveredValueSnapshot = challan.DeliveredValueSnapshot
            });
        }
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "One or more challans were reserved concurrently; reload the unbilled list." });
        }
        return ApplicationResult.Created($"/api/v1/m10/invoices/{invoiceId}", new
        {
            invoice.InvoiceId, invoice.Status, invoice.TaxTreatment,
            invoice.TaxableAmount, invoice.ChargesTaxableAmount,
            invoice.CgstAmount, invoice.SgstAmount, invoice.IgstAmount,
            invoice.TcsAmount, invoice.RoundOffAmount, invoice.TotalAmount,
            tcsSummary = tcsResult.Summary,
            message = "Draft saved. Posting will revalidate verified delivery, tenant mappings, numbering and accounting-period controls."
        });
    }

    public async Task<ApplicationResult> CancelDraftAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == invoice.BranchId))
            return ApplicationResult.Forbid();
        if (invoice.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "Only a draft can be cancelled here; posted invoices require controlled reversal." });
        if (invoice.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Invoice draft changed. Reload before cancelling." });
        var links = await db.Set<M10InvoiceChallan>().Where(x => x.InvoiceId == invoiceId).ToListAsync(ct);
        db.RemoveRange(links);
        invoice.Status = "Cancelled";
        invoice.Version++;
        db.Add(new M10InvoiceEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ActorUserId = actorUserId,
            EventType = "Draft cancelled",
            DetailJson = JsonSerializer.Serialize(new { reason = request.Reason.Trim() }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Invoice draft changed concurrently; reload and retry." });
        }
        return ApplicationResult.Ok(new { invoice.InvoiceId, invoice.Status, releasedChallanCount = links.Count });
    }

    public async Task<ApplicationResult> PostInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == invoice.BranchId))
            return ApplicationResult.Forbid();
        if (invoice.Status == "Posted" && invoice.VoucherId is { } alreadyPosted)
            return ApplicationResult.Ok(new { invoice.InvoiceId, invoice.Number, invoice.Status, voucherId = alreadyPosted, idempotent = true });
        if (invoice.Version != request.Version || invoice.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "The invoice changed or is no longer a draft." });
        try
        {
            M10Rules.RequirePostableInvoice(invoice.Status, invoice.InvoiceType, invoice.DisputeHold,
                invoice.TotalAmount, invoice.TaxableAmount, invoice.CgstAmount, invoice.SgstAmount,
                invoice.IgstAmount, invoice.TcsAmount);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Entry(invoice).ReloadAsync(ct);
            if (invoice.Status == "Posted" && invoice.VoucherId is { } concurrentPost)
                return ApplicationResult.Ok(new { invoice.InvoiceId, invoice.Number, invoice.Status, voucherId = concurrentPost, idempotent = true });
            if (invoice.Version != request.Version || invoice.Status != "Draft")
                return ApplicationResult.Conflict(new { detail = "The invoice changed during posting; reload and retry." });

            var links = await db.Set<M10InvoiceChallan>().Where(x => x.InvoiceId == invoice.InvoiceId).ToListAsync(ct);
            if (links.Count == 0)
                throw new ValidationException("An invoice must contain at least one verified delivery challan.");
            var challanIds = links.Select(x => x.ChallanId).ToArray();
            var challans = await db.Set<M09DeliveryChallan>().Where(x => challanIds.Contains(x.ChallanId)).ToListAsync(ct);
            if (challans.Count != links.Count || challans.Any(x => x.Status != "Delivered" || x.EvidenceState != "Verified" ||
                    x.ReceiverVerifiedAt is null || string.IsNullOrWhiteSpace(x.ReceiverName) ||
                    (string.IsNullOrWhiteSpace(x.SignatureReference) && string.IsNullOrWhiteSpace(x.PhotoReference)) ||
                    x.InvoiceId is not null && x.InvoiceId != invoice.InvoiceId))
                throw new ValidationException("Every invoice challan must retain verified receiver evidence and be unbilled.");
            var tripIds = challans.Select(x => x.TripId).Distinct().ToArray();
            var persistedTrips = await db.Set<M08Trip>().Where(x => tripIds.Contains(x.TripId)).ToListAsync(ct);
            if (persistedTrips.Count != tripIds.Length || challans.Any(challan =>
                    !persistedTrips.Any(trip => M10Rules.IsInvoiceEligible(challan, trip, invoice.InvoiceId))))
                throw new ValidationException("The persisted M08 delivery and M09 challan must retain matching completed receiver-verification facts.");

            var lines = await db.Set<M10InvoiceLine>().Where(x => x.InvoiceId == invoice.InvoiceId).ToListAsync(ct);
            if (lines.Count == 0 || lines.Any(x => x.Quantity <= 0 || x.TaxableAmount < 0 || x.TotalAmount < 0))
                throw new ValidationException("Invoice lines must contain positive delivered quantities and non-negative amounts.");
            var orderLineIds = lines.Select(x => x.SalesOrderLineId).Distinct().ToArray();
            var orderLines = await db.Set<M06SalesOrderLine>().Where(x => orderLineIds.Contains(x.LineId)).ToListAsync(ct);
            if (orderLines.Count != orderLineIds.Length)
                throw new ValidationException("An invoice source sales-order line is missing.");
            foreach (var line in lines)
            {
                var source = orderLines.Single(x => x.LineId == line.SalesOrderLineId);
                if (source.DeliveredQuantity - source.InvoicedQuantity < line.Quantity)
                    throw new ValidationException("Invoice quantity exceeds the unbilled delivered quantity.");
                source.InvoicedQuantity += line.Quantity;
            }

            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var required = new List<string> { M12MappingCodes.Receivables };
            if (invoice.TaxableAmount > 0) required.Add(M12MappingCodes.Revenue);
            if (invoice.CgstAmount != 0) required.Add(M12MappingCodes.OutputCgst);
            if (invoice.SgstAmount != 0) required.Add(M12MappingCodes.OutputSgst);
            if (invoice.IgstAmount != 0) required.Add(M12MappingCodes.OutputIgst);
            if (invoice.TcsAmount != 0) required.Add(M12MappingCodes.TcsPayable);
            if (invoice.RoundOffAmount != 0) required.Add(M12MappingCodes.RoundOff);
            var mapped = await LedgerMappingResolver.Resolve(db, setup, invoice.BranchId,
                invoice.BranchGstinSnapshot, invoice.InvoiceDate, required, ct);

            var fyStart = invoice.InvoiceDate.Year - (invoice.InvoiceDate.Month < (setup.StartMonth ?? 4) ? 1 : 0);
            var series = setup.Series.SingleOrDefault(x => x.BranchId == invoice.BranchId &&
                x.Document.Equals("Invoice", StringComparison.OrdinalIgnoreCase))
                ?? throw new ValidationException("Configure an Invoice numbering series for this branch before posting.");
            var sequences = await db.Database.SqlQuery<long>($"""
                INSERT INTO m09_challan_number_counter
                    ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart", "NextNumber")
                VALUES ({tenantId}, {invoice.BranchId}, {"Invoice"}, {fyStart}, 2)
                ON CONFLICT ("TenantId", "BranchId", "DocumentCode", "FinancialYearStart")
                DO UPDATE SET "NextNumber" = m09_challan_number_counter."NextNumber" + 1
                RETURNING "NextNumber" - 1 AS "Value"
                """).ToListAsync(ct);
            invoice.Number = SetupRules.Number(series, setup.StartMonth ?? 4, invoice.InvoiceDate, sequences.Single());

            var journal = new List<M12LineDraft>
            {
                new(mapped[M12MappingCodes.Receivables], invoice.CustomerPartyId, invoice.BranchId, invoice.SiteId,
                    null, null, $"Invoice {invoice.Number} receivable", invoice.TotalAmount, 0)
            };
            void Credit(string code, decimal amount, string label)
            {
                if (amount != 0) journal.Add(new M12LineDraft(mapped[code], null, invoice.BranchId,
                    invoice.SiteId, null, null, $"Invoice {invoice.Number} {label}", 0, amount));
            }
            Credit(M12MappingCodes.Revenue, invoice.TaxableAmount, "revenue");
            Credit(M12MappingCodes.OutputCgst, invoice.CgstAmount, "output CGST");
            Credit(M12MappingCodes.OutputSgst, invoice.SgstAmount, "output SGST");
            Credit(M12MappingCodes.OutputIgst, invoice.IgstAmount, "output IGST");
            Credit(M12MappingCodes.TcsPayable, invoice.TcsAmount, "TCS payable");
            if (invoice.RoundOffAmount > 0)
                journal.Add(new M12LineDraft(mapped[M12MappingCodes.RoundOff], null, invoice.BranchId,
                    invoice.SiteId, null, null, $"Invoice {invoice.Number} round off", 0, invoice.RoundOffAmount));
            else if (invoice.RoundOffAmount < 0)
                journal.Add(new M12LineDraft(mapped[M12MappingCodes.RoundOff], null, invoice.BranchId,
                    invoice.SiteId, null, null, $"Invoice {invoice.Number} round off", -invoice.RoundOffAmount, 0));

            var now = DateTimeOffset.UtcNow;
            var periodLocked = await db.Set<M12FinancialPeriod>().AsNoTracking().AnyAsync(x =>
                invoice.InvoiceDate >= x.PeriodStart && invoice.InvoiceDate <= x.PeriodEnd && x.IsLocked, ct);
            if (periodLocked)
                throw new ValidationException("The invoice date falls in a locked accounting period.");
            var customer = await db.Set<M03Party>().AsNoTracking().SingleAsync(x => x.PartyId == invoice.CustomerPartyId, ct);
            invoice.DueDate = invoice.InvoiceDate.AddDays(Math.Max(0, customer.CreditDays));
            invoice.Status = "Posting";
            invoice.Version++;
            var posted = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, invoice.BranchId, invoice.InvoiceDate,
                "Sales", "M10", invoice.InvoiceId, $"M10:{invoice.InvoiceId}:post",
                $"Sales invoice {invoice.Number}", journal, false), ct);
            invoice.VoucherId = posted.VoucherId;
            invoice.Status = "Posted";
            invoice.PostedAt = now;
            invoice.PostedByUserId = actorUserId;
            invoice.PostingSnapshotJson = JsonSerializer.Serialize(new
            {
                posted.VoucherId, posted.Number, posted.TotalDebit, posted.TotalCredit,
                reason = request.Reason.Trim(), mappingCodes = required
            }, Json);
            foreach (var challan in challans)
            {
                challan.InvoiceId = invoice.InvoiceId;
                challan.Version++;
                db.Add(new M09ChallanEvent
                {
                    TenantId = tenantId, EventId = Guid.NewGuid(), ChallanId = challan.ChallanId,
                    ActorUserId = actorUserId, EventType = "Invoiced",
                    DetailJson = JsonSerializer.Serialize(new { invoice.InvoiceId, invoice.Number }, Json), OccurredAt = now
                });
            }
            db.Add(new M10InvoiceEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), InvoiceId = invoice.InvoiceId,
                ActorUserId = actorUserId, EventType = "Posted",
                DetailJson = JsonSerializer.Serialize(new { request.Reason, posted.VoucherId, posted.Number }, Json), OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { invoice.InvoiceId, invoice.Number, invoice.Status, voucherId = posted.VoucherId, voucherNumber = posted.Number, invoice.DueDate });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The invoice, delivery or order changed concurrently; no posting was committed." });
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "A concurrent posting or numbering conflict occurred; no posting was committed." });
        }
    }

    public async Task<ApplicationResult> CancelPostedInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == invoice.BranchId))
            return ApplicationResult.Forbid();
        if (invoice.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Invoice changed. Reload before cancelling." });

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, ct);
        try
        {
            await db.Entry(invoice).ReloadAsync(ct);
            if (invoice.Version != request.Version)
                return ApplicationResult.Conflict(new { detail = "Invoice changed during cancellation. Reload and retry." });

            var hasAllocations = await db.Set<M11Receipt>().AnyAsync(r => r.WriteOffInvoiceId == invoiceId && r.WriteOffVoucherId != null, ct) || await (
                from alloc in db.Set<M11ReceiptAllocation>().AsNoTracking()
                join receipt in db.Set<M11Receipt>().AsNoTracking()
                    on new { alloc.TenantId, alloc.ReceiptId } equals new { receipt.TenantId, receipt.ReceiptId }
                where alloc.InvoiceId == invoiceId && receipt.Status == "Posted"
                select alloc.AllocationId).AnyAsync(ct);
            try
            {
                M10Rules.RequireCancellablePostedInvoice(
                    invoice.Status, invoice.VoucherId is not null, hasAllocations,
                    !string.IsNullOrWhiteSpace(invoice.Irn), invoice.IrnCancelledAt is not null);
            }
            catch (InvalidOperationException ex)
            {
                return ApplicationResult.Conflict(new { detail = ex.Message });
            }

            if (invoice.VoucherId is not { } originalVoucherId)
                return ApplicationResult.Conflict(new { detail = "The posted invoice has no linked accounting voucher." });
            var originalVoucher = await db.Set<M12Voucher>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.VoucherId == originalVoucherId &&
                                           x.Status == "Posted" && x.SourceModule == "M10" &&
                                           x.SourceEntityId == invoiceId, ct);
            if (originalVoucher is null)
                return ApplicationResult.Conflict(new { detail = "The linked M12 voucher is missing or does not belong to this invoice." });

            var invoiceLinks = await db.Set<M10InvoiceChallan>()
                .Where(x => x.InvoiceId == invoiceId && x.ReleasedAt == null).ToListAsync(ct);
            if (invoiceLinks.Count == 0)
                return ApplicationResult.Conflict(new { detail = "No active delivery-challan reservations were found for this invoice." });
            var challanIds = invoiceLinks.Select(x => x.ChallanId).ToArray();
            var challans = await db.Set<M09DeliveryChallan>()
                .Where(x => challanIds.Contains(x.ChallanId)).ToListAsync(ct);
            if (challans.Count != invoiceLinks.Count ||
                challans.Any(x => x.InvoiceId != invoiceId || x.Status != "Delivered"))
                return ApplicationResult.Conflict(new { detail = "The linked delivery challans changed; cancellation was not applied." });

            var invoiceLines = await db.Set<M10InvoiceLine>()
                .Where(x => x.InvoiceId == invoiceId).ToListAsync(ct);
            if (invoiceLines.Count == 0)
                return ApplicationResult.Conflict(new { detail = "The posted invoice has no source lines; cancellation cannot restore delivered quantities safely." });
            var lineQuantities = invoiceLines.GroupBy(x => x.SalesOrderLineId)
                .Select(group => new { LineId = group.Key, Quantity = group.Sum(x => x.Quantity) }).ToArray();
            var orderLineIds = lineQuantities.Select(x => x.LineId).ToArray();
            var orderLines = await db.Set<M06SalesOrderLine>()
                .Where(x => orderLineIds.Contains(x.LineId)).ToListAsync(ct);
            if (orderLines.Count != orderLineIds.Length ||
                lineQuantities.Any(quantity =>
                {
                    var source = orderLines.SingleOrDefault(x => x.LineId == quantity.LineId);
                    return source is null || source.InvoicedQuantity < quantity.Quantity;
                }))
                return ApplicationResult.Conflict(new { detail = "Order invoiced quantities no longer reconcile to this invoice." });

            var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
                .Where(x => x.VoucherId == originalVoucherId)
                .OrderBy(x => x.VoucherLineId).ToListAsync(ct);
            IReadOnlyList<M12LineDraft> reversalLines;
            try
            {
                reversalLines = M12Rules.ReversalLines(originalLines);
            }
            catch (InvalidOperationException ex)
            {
                return ApplicationResult.Conflict(new { detail = $"The source voucher cannot be reversed safely: {ex.Message}" });
            }

            var now = DateTimeOffset.UtcNow;
            var reversed = await posting.PostAsync(new M12PostCommand(
                tenantId, actorUserId, invoice.BranchId,
                DateOnly.FromDateTime(now.UtcDateTime), "Sales", "M10", invoiceId,
                $"M10:{invoiceId}:cancel", $"Cancellation of sales invoice {invoice.Number}: {request.Reason.Trim()}",
                reversalLines, false, originalVoucherId), ct);

            foreach (var link in invoiceLinks) link.ReleasedAt = now;
            foreach (var challan in challans)
            {
                challan.InvoiceId = null;
                challan.Version++;
                db.Add(new M09ChallanEvent
                {
                    TenantId = tenantId, EventId = Guid.NewGuid(), ChallanId = challan.ChallanId,
                    ActorUserId = actorUserId, EventType = "Invoice cancellation released",
                    DetailJson = JsonSerializer.Serialize(new
                    {
                        invoiceId, invoice.Number, reversalVoucherId = reversed.VoucherId
                    }, Json),
                    OccurredAt = now
                });
            }
            foreach (var quantity in lineQuantities)
                orderLines.Single(x => x.LineId == quantity.LineId).InvoicedQuantity -= quantity.Quantity;

            invoice.Status = "Cancelled";
            invoice.Version++;
            db.Add(new M10InvoiceEvent
            {
                TenantId = tenantId, EventId = Guid.NewGuid(), InvoiceId = invoiceId,
                ActorUserId = actorUserId, EventType = "Posted invoice cancelled",
                DetailJson = JsonSerializer.Serialize(new
                {
                    reason = request.Reason.Trim(), originalVoucherId,
                    reversalVoucherId = reversed.VoucherId, reversalVoucherNumber = reversed.Number,
                    releasedChallanCount = challans.Count
                }, Json),
                OccurredAt = now
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new
            {
                invoice.InvoiceId, invoice.Status, originalVoucherId,
                reversalVoucherId = reversed.VoucherId, reversalVoucherNumber = reversed.Number,
                releasedChallanCount = challans.Count
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Invoice, challan or order data changed concurrently; cancellation was not committed." });
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "A concurrent cancellation or accounting conflict occurred; cancellation was not committed." });
        }
    }

    public async Task<ApplicationResult> RecordEInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10RecordEInvoiceRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == invoice.BranchId))
            return ApplicationResult.Forbid();
        if (invoice.Status != "Posted")
            return ApplicationResult.Conflict(new { detail = "Only a posted invoice can record e-invoice IRN details." });
        if (invoice.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Invoice changed. Reload before recording e-invoice details." });
        if (!string.IsNullOrWhiteSpace(invoice.Irn))
            return ApplicationResult.Conflict(new { detail = "An IRN is already recorded on this invoice." });
        if (await M12PostingEngine.FiledGstPeriods(db, tenantId, invoice.InvoiceDate).AnyAsync(ct))
            return ApplicationResult.Conflict(new { detail = "IRN and e-way details cannot change after the invoice's GST month is filed." });

        invoice.Irn = request.Irn.Trim();
        invoice.AckNumber = request.AckNumber.Trim();
        invoice.AckAt = request.AckAt;
        invoice.EInvoiceStatus = "Generated";
        if (!string.IsNullOrWhiteSpace(request.EwayBillNumber))
        {
            invoice.EwayBillNumber = request.EwayBillNumber.Trim();
            invoice.EwayBillValidUntil = request.EwayBillValidUntil;
        }
        invoice.Version++;
        var now = DateTimeOffset.UtcNow;
        db.Add(new M10InvoiceEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ActorUserId = actorUserId,
            EventType = "E-invoice IRN recorded",
            DetailJson = JsonSerializer.Serialize(new
            {
                irn = invoice.Irn, ackNumber = invoice.AckNumber, ackAt = invoice.AckAt,
                ewayBillNumber = invoice.EwayBillNumber
            }, Json),
            OccurredAt = now
        });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Invoice changed concurrently; reload and retry." });
        }
        return ApplicationResult.Ok(new
        {
            invoice.InvoiceId, invoice.EInvoiceStatus, invoice.Irn, invoice.AckNumber,
            invoice.AckAt, invoice.EwayBillNumber, invoice.EwayBillValidUntil, invoice.Version
        });
    }

    public async Task<ApplicationResult> CancelIrnAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10CancelIrnRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var invoice = await db.Set<M10Invoice>().SingleOrDefaultAsync(x => x.InvoiceId == invoiceId, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == invoice.BranchId))
            return ApplicationResult.Forbid();
        if (invoice.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Invoice changed. Reload before recording IRN cancellation." });
        if (await M12PostingEngine.FiledGstPeriods(db, tenantId, invoice.InvoiceDate).AnyAsync(ct))
            return ApplicationResult.Conflict(new { detail = "IRN cancellation cannot change an invoice in a filed GST month. Use an authorized correction in an open month." });

        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var now = DateTimeOffset.UtcNow;
        try
        {
            M10Rules.RequireIrnCancellableOnPortal(
                invoice.Status, invoice.Irn, invoice.AckAt, invoice.IrnCancelledAt,
                setup.M10EInvoiceCancellationWindowHours, now, request.Reason);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }

        invoice.IrnCancelledAt = now;
        invoice.IrnCancelReason = request.Reason.Trim();
        invoice.EInvoiceStatus = "Cancelled";
        invoice.Version++;
        db.Add(new M10InvoiceEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            InvoiceId = invoiceId,
            ActorUserId = actorUserId,
            EventType = "IRN portal cancellation recorded",
            DetailJson = JsonSerializer.Serialize(new
            {
                irn = invoice.Irn, reason = invoice.IrnCancelReason,
                windowHours = setup.M10EInvoiceCancellationWindowHours
            }, Json),
            OccurredAt = now
        });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Invoice changed concurrently; reload and retry." });
        }
        return ApplicationResult.Ok(new
        {
            invoice.InvoiceId, invoice.EInvoiceStatus, invoice.IrnCancelledAt,
            invoice.IrnCancelReason, invoice.Version
        });
    }

    public async Task<ApplicationResult> UpdateSettingsAsync(
        Guid actorUserId, M10UpdateSettingsRequest request, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().SingleAsync(ct);
        if (tenant.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant settings changed concurrently; reload before retrying." });

        var beforeJson = tenant.Configuration;
        var setup = TenantSetupJson.Decode(tenant);
        setup.M10TcsEnabled = request.TcsEnabled;
        setup.M10TcsAnnualThreshold = decimal.Round(request.TcsAnnualThreshold, 2, MidpointRounding.AwayFromZero);
        setup.M10TcsRatePercent = decimal.Round(request.TcsRatePercent, 4, MidpointRounding.AwayFromZero);
        setup.M10EInvoiceCancellationWindowHours = request.EInvoiceCancellationWindowHours;
        tenant.Configuration = TenantSetupJson.Encode(setup);
        tenant.Version++;
        db.Add(new SetupEvent
        {
            TenantId = tenant.TenantId,
            Id = Guid.NewGuid(),
            Actor = actorUserId.ToString(),
            Action = "M10 tax and e-invoice settings updated",
            Before = beforeJson,
            After = tenant.Configuration,
            At = DateTimeOffset.UtcNow
        });
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "Tenant settings changed concurrently; reload before retrying." });
        }
        return ApplicationResult.Ok(new
        {
            tcsEnabled = request.TcsEnabled,
            tcsAnnualThreshold = request.TcsAnnualThreshold,
            tcsRatePercent = request.TcsRatePercent,
            eInvoiceCancellationWindowHours = request.EInvoiceCancellationWindowHours
        });
    }

    // ── US-M10-06: Bulk invoice run ──────────────────────────────────────────
    public async Task<ApplicationResult> RunBulkInvoiceAsync(
        Guid actorUserId, Guid tenantId, M10BulkInvoiceRunRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        // Gather eligible challan groups for the branch
        var eligible = await db.Set<M09DeliveryChallan>().AsNoTracking()
            .Where(x => x.BranchId == request.BranchId && x.TenantId == tenantId
                && x.Status == "Delivered" && x.EvidenceState == "Verified"
                && x.ReceiverVerifiedAt != null && x.InvoiceId == null
                && !db.Set<M10InvoiceChallan>().Any(link => link.ChallanId == x.ChallanId && link.ReleasedAt == null))
            .ToListAsync(ct);

        if (eligible.Count == 0)
            return ApplicationResult.Ok(new { Created = 0, Skipped = 0, Errors = Array.Empty<string>() });

        var groups = eligible
            .GroupBy(c => new { c.CustomerPartyId, c.SiteId })
            .ToArray();

        int created = 0, skipped = 0;
        var errors = new List<string>();

        foreach (var group in groups)
        {
            try
            {
                var challanIds = group.Select(c => c.ChallanId).ToArray();
                var draftKey = $"bulk-{request.IdempotencyKey}-{group.Key.CustomerPartyId}-{group.Key.SiteId}";
                var draftReq = new M10CreateDraftRequest(
                    ChallanIds: challanIds,
                    InvoiceDate: request.InvoiceDate,
                    Notes: request.Notes,
                    IdempotencyKey: draftKey);

                var draftResult = await CreateDraftAsync(actorUserId, tenantId, draftReq, scopes, ct);
                if (draftResult.Kind != ApplicationResultKind.Created)
                {
                    errors.Add($"Group {group.Key.CustomerPartyId}/{group.Key.SiteId}: draft failed");
                    skipped++;
                    continue;
                }

                // Extract invoice ID from result location or lookup
                Guid draftId = Guid.Empty;
                if (!string.IsNullOrEmpty(draftResult.Location) &&
                    Guid.TryParse(draftResult.Location.Split('/').Last(), out var parsedId))
                {
                    draftId = parsedId;
                }
                else
                {
                    var newInvoice = await db.Set<M10Invoice>().AsNoTracking()
                        .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.IdempotencyKey == draftKey, ct);
                    if (newInvoice != null) draftId = newInvoice.InvoiceId;
                }

                if (draftId == Guid.Empty)
                {
                    skipped++;
                    continue;
                }

                var postResult = await PostInvoiceAsync(actorUserId, tenantId, draftId,
                    new M10InvoiceActionRequest(1, $"Bulk invoice run: {request.IdempotencyKey}"), scopes, ct);

                if (postResult.Kind == ApplicationResultKind.Ok) created++;
                else
                {
                    errors.Add($"Group {group.Key.CustomerPartyId}/{group.Key.SiteId}: post failed");
                    skipped++;
                }
            }
            catch (Exception ex)
            {
                errors.Add($"Group {group.Key.CustomerPartyId}/{group.Key.SiteId}: exception — {ex.Message}");
                skipped++;
            }
        }

        return ApplicationResult.Ok(new { Created = created, Skipped = skipped, Errors = errors.ToArray() });
    }
}
