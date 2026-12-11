using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Procurement;
using Berynx.Domain.Accounting;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Domain.Procurement.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementWriteStore
{
    public async Task<ApplicationResult> Reverse(Guid actorId, Guid tenantId, Guid purchaseOrderId, Guid invoiceId,
        M07SupplierInvoiceReversal request, CancellationToken ct)
    {
        var order = await InvoiceOrder(actorId, purchaseOrderId, ct, IM07SupplierInvoices.ReversePermission);
        if (order is null) return ApplicationResult.NotFound();
        if (request.ReversalDate == default || string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length > 200)
            throw new ValidationException("A valid reversal date and a reason of 1–200 characters are required.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invoice = await db.Set<M07SupplierInvoice>().SingleOrDefaultAsync(x =>
                x.PurchaseOrderId == purchaseOrderId && x.SupplierInvoiceId == invoiceId, ct);
            if (invoice?.JournalId is not { } originalId || invoice.SubmissionFingerprint is null)
                return ApplicationResult.NotFound();
            if (invoice.Status == "Cancelled") return InvoiceResult(invoice);
            if (invoice.Version != request.Version || invoice.Status != "Posted" ||
                invoice.PaidAmount != 0 || invoice.TdsWithheld != 0 || request.ReversalDate < invoice.InvoiceDate)
                return ApplicationResult.Conflict(new { detail = "Only the current version of an unpaid invoice can be reversed on or after its invoice date." });
            var original = await db.Set<M12Voucher>().AsNoTracking().SingleOrDefaultAsync(x =>
                x.VoucherId == originalId && x.SourceModule == "M07" && x.SourceEntityId == invoiceId, ct);
            if (original is null) return ApplicationResult.Conflict(new { detail = "The original M07 purchase voucher could not be verified." });
            var originalLines = await db.Set<M12VoucherLine>().AsNoTracking().Where(x => x.VoucherId == originalId)
                .OrderBy(x => x.VoucherLineId).ToListAsync(ct);
            var reason = request.Reason.Trim();
            var reversed = await posting.PostAsync(new M12PostCommand(tenantId, actorId, original.BranchId,
                request.ReversalDate, original.VoucherType, "M07", invoiceId, $"M07:{invoiceId}:reverse",
                $"Reversal of {invoice.Number}: {reason}", M12Rules.ReversalLines(originalLines), false, originalId), ct);
            invoice.Status = "Cancelled";
            invoice.Version++;
            db.Add(Activity(tenantId, actorId, "SupplierInvoice", invoiceId, "Reversed",
                new { invoice.JournalId, ReversalVoucherId = reversed.VoucherId, reason }, DateTimeOffset.UtcNow));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return InvoiceResult(invoice);
        }
        catch (PostgresException ex) when (IsPostingConflict(ex))
        {
            return ApplicationResult.Conflict(new { detail = "The invoice changed while reversing. Reload and retry." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsPostingConflict(pg) ||
            ex is DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The invoice changed while reversing. Reload and retry." });
        }
    }

    public async Task<ApplicationResult> Resume(Guid actorId, Guid tenantId, Guid purchaseOrderId,
        Guid supplierInvoiceId, CancellationToken ct)
    {
        if (await InvoiceOrder(actorId, purchaseOrderId, ct) is null) return ApplicationResult.NotFound();
        var invoice = await db.Set<M07SupplierInvoice>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.PurchaseOrderId == purchaseOrderId && x.SupplierInvoiceId == supplierInvoiceId &&
            x.SubmissionFingerprint != null, ct);
        if (invoice is null) return ApplicationResult.NotFound();
        if (invoice.JournalId.HasValue) return InvoiceResult(invoice);
        var frozen = await db.Set<M07SupplierInvoiceLine>().AsNoTracking()
            .Where(x => x.SupplierInvoiceId == supplierInvoiceId).ToListAsync(ct);
        var place = "";
        var lines = new List<M07SupplierInvoiceMatch>();
        foreach (var line in frozen)
        {
            using var snapshot = JsonDocument.Parse(line.TaxSnapshotJson);
            var evidence = snapshot.RootElement;
            place = evidence.GetProperty("placeOfSupply").GetString()!;
            lines.Add(new M07SupplierInvoiceMatch(line.GoodsReceiptLineId!.Value, line.Quantity, line.Rate,
                evidence.GetProperty("cgst").GetDecimal(), evidence.GetProperty("sgst").GetDecimal(),
                evidence.GetProperty("igst").GetDecimal(), line.ItcEligible));
        }
        return await Submit(actorId, tenantId, purchaseOrderId, new M07SupplierInvoiceSubmission(
            supplierInvoiceId, invoice.SupplierInvoiceNumber, invoice.InvoiceDate, invoice.DueDate,
            place, invoice.Total, invoice.Notes, lines.ToArray(), ForwardChargeConfirmed: true), ct);
    }

    public async Task<ApplicationResult> Options(Guid actorId, Guid purchaseOrderId, CancellationToken ct)
    {
        var order = await InvoiceOrder(actorId, purchaseOrderId, ct);
        if (order is null) return ApplicationResult.NotFound();
        var matches = await InvoiceMatches(order).ToListAsync(ct);
        var billed = await BilledQuantities(purchaseOrderId, ct);
        return ApplicationResult.Ok(matches.Select(x => new
        {
            x.ReceiptLine.GoodsReceiptLineId, x.Receipt.GoodsReceiptId,
            ReceiptNumber = x.Receipt.Number, x.Receipt.ReceiptDate, x.OrderLine.ProductNameSnapshot,
            x.Receipt.DirectSiteTripId, x.Receipt.SupplierDeliveryReference,
            x.OrderLine.UnitCode, x.OrderLine.OrderedQuantity, x.ReceiptLine.ReceivedQuantity,
            AcceptedQuantity = Available(x.ReceiptLine, 0), x.OrderLine.Rate, x.OrderLine.GstPercent,
            AvailableQuantity = Available(x.ReceiptLine, billed.ByReceipt.GetValueOrDefault(x.ReceiptLine.GoodsReceiptLineId))
        }).OrderBy(x => x.ReceiptDate).ThenBy(x => x.GoodsReceiptLineId));
    }

    public async Task<ApplicationResult> Submit(Guid actorId, Guid tenantId, Guid purchaseOrderId,
        M07SupplierInvoiceSubmission request, CancellationToken ct)
    {
        var order = await InvoiceOrder(actorId, purchaseOrderId, ct);
        if (order is null) return ApplicationResult.NotFound();
        ValidateInvoice(request);
        if (!request.ForwardChargeConfirmed)
            throw new ValidationException("Confirm that the document uses the supported forward-charge purchase treatment.");
        var supplierNumber = request.SupplierInvoiceNumber.Trim().ToUpperInvariant();
        var placeOfSupply = request.PlaceOfSupplyStateCode.Trim();
        var reason = request.VarianceReason?.Trim() ?? "";
        var inputs = request.Lines.OrderBy(x => x.GoodsReceiptLineId).Select(x => x with
        {
            Quantity = Normalize(x.Quantity), Rate = Normalize(x.Rate), Cgst = Normalize(x.Cgst),
            Sgst = Normalize(x.Sgst), Igst = Normalize(x.Igst)
        }).ToArray();
        var fingerprint = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            purchaseOrderId, supplierNumber, placeOfSupply, request.InvoiceDate, request.DueDate,
            documentTotal = Normalize(request.DocumentTotal), reason, inputs
        }, Json)));
        var branchId = order.BranchId!.Value;
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var invoices = db.Set<M07SupplierInvoice>();
            var invoice = await invoices.SingleOrDefaultAsync(x => x.SupplierInvoiceId == request.SubmissionId, ct);
            if (invoice is not null)
            {
                if (invoice.PurchaseOrderId != purchaseOrderId || invoice.SubmissionFingerprint != fingerprint)
                    return ApplicationResult.Conflict(new { detail = "This submission already identifies a different supplier invoice." });
                if (invoice.JournalId.HasValue) return InvoiceResult(invoice);
                if (invoice.Status != "Pending approval")
                    return ApplicationResult.Conflict(new { detail = "The supplier invoice is no longer eligible to post." });
            }
            else if (await invoices.AnyAsync(x => x.SupplierPartyId == order.SupplierPartyId &&
                x.SupplierInvoiceNumber.ToUpper() == supplierNumber && x.InvoiceDate == request.InvoiceDate, ct))
                return ApplicationResult.Conflict(new { detail = "This supplier document is already recorded." });

            var supplier = await db.Set<M03Party>().AsNoTracking().SingleAsync(x => x.PartyId == order.SupplierPartyId, ct);
            var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
            var branch = setup.Branches.SingleOrDefault(x => x.Id == branchId)
                ?? throw new ValidationException("The purchase order branch must be configured.");
            var supplierGstin = order.SupplierGstinSnapshot.Trim();
            if (supplierGstin.Length != 15 || branch.Gstin is not { Length: 15 })
                throw new ValidationException("This posting flow requires a registered supplier and buying branch.");
            var interstate = supplierGstin[..2] != placeOfSupply;
            var receiptIds = inputs.Select(x => x.GoodsReceiptLineId).ToArray();
            var matches = await InvoiceMatches(order).Where(x => receiptIds.Contains(x.ReceiptLine.GoodsReceiptLineId))
                .ToDictionaryAsync(x => x.ReceiptLine.GoodsReceiptLineId, ct);
            var billed = await BilledQuantities(purchaseOrderId, ct);
            var lines = new List<M07SupplierInvoiceLine>();
            var variances = new List<object>();
            foreach (var input in inputs)
            {
                if (!matches.TryGetValue(input.GoodsReceiptLineId, out var match))
                    throw new ValidationException("Every line must reference a posted goods receipt for this order, branch and supplier.");
                var source = match.OrderLine;
                var receiptLine = match.ReceiptLine;
                var available = Available(receiptLine, billed.ByReceipt.GetValueOrDefault(input.GoodsReceiptLineId));
                if (input.Quantity > available)
                    throw new ValidationException("Invoice quantity exceeds the remaining accepted receipt quantity. Obtain a corrected document or receipt.");
                var totalOrderedLineBilled = billed.ByOrder.GetValueOrDefault(source.PurchaseOrderLineId) + input.Quantity;
                billed.ByOrder[source.PurchaseOrderLineId] = totalOrderedLineBilled;
                if (input.Rate != source.Rate || totalOrderedLineBilled > source.OrderedQuantity)
                    variances.Add(new { source.PurchaseOrderLineId, source.Rate, InvoiceRate = input.Rate,
                        source.OrderedQuantity, CumulativeInvoiceQuantity = totalOrderedLineBilled, match.ReceiptLine.GoodsReceiptLineId });

                var product = await db.Set<M03Product>().AsNoTracking().SingleAsync(x => x.ProductId == source.ProductId, ct);
                var tax = await ResolvePurchaseTax(product, supplier, branch, request.InvoiceDate, ct);
                if (input.Rate > 9999999999999999m / input.Quantity)
                    throw new ValidationException("Supplier invoice amounts exceed the supported range.");
                var taxable = RoundMoney(input.Quantity * input.Rate);
                var expectedTax = SupplierSettlementPolicy.SupplierInvoiceTax(taxable, tax.Rate, interstate);
                if ((input.Cgst, input.Sgst, input.Igst) != expectedTax)
                    throw new ValidationException("Document GST does not match the evidenced place of supply and approved invoice-date rate.");
                using var rateEvidence = JsonDocument.Parse(tax.Snapshot);
                lines.Add(new M07SupplierInvoiceLine
                {
                    TenantId = tenantId, InvoiceLineId = Guid.NewGuid(), SupplierInvoiceId = request.SubmissionId,
                    ProductId = source.ProductId, PurchaseOrderLineId = source.PurchaseOrderLineId,
                    GoodsReceiptLineId = receiptLine.GoodsReceiptLineId, Description = source.ProductNameSnapshot,
                    HsnCode = product.HsnCode, UnitCode = source.UnitCode, Quantity = input.Quantity, Rate = input.Rate,
                    TaxableAmount = taxable, GstPercent = tax.Rate, TaxAmount = input.Cgst + input.Sgst + input.Igst,
                    ItcEligible = input.ItcEligible!.Value,
                    TaxSnapshotJson = JsonSerializer.Serialize(new
                    {
                        schemaVersion = 1, rateEvidence = rateEvidence.RootElement, placeOfSupply, supplierGstin,
                        branchGstin = branch.Gstin, input.Cgst, input.Sgst, input.Igst, input.ItcEligible,
                        cost = new { basis = "Posted supplier invoice excluding GST", order.SourceSalesOrderId,
                            source.SourceSalesOrderLineId, source.PurchaseOrderLineId, match.Receipt.GoodsReceiptId,
                            match.Receipt.DirectSiteTripId, match.Receipt.SupplierDeliveryReference,
                            receiptLine.GoodsReceiptLineId, source.ProductId, source.UnitCode, input.Quantity, input.Rate,
                            amount = taxable }
                    }, Json)
                });
            }
            var subtotal = lines.Sum(x => x.TaxableAmount);
            var taxTotal = lines.Sum(x => x.TaxAmount);
            if (subtotal + taxTotal != request.DocumentTotal)
                throw new ValidationException("The matched taxable amounts and GST must equal the supplier document total.");
            if (invoice is null)
            {
                invoice = new M07SupplierInvoice
                {
                    TenantId = tenantId, SupplierInvoiceId = request.SubmissionId,
                    Number = "D-" + request.SubmissionId.ToString("N"), PurchaseOrderId = purchaseOrderId,
                    SupplierPartyId = order.SupplierPartyId, SupplierInvoiceNumber = supplierNumber,
                    InvoiceDate = request.InvoiceDate, DueDate = request.DueDate, RecordedByUserId = actorId,
                    SubmissionFingerprint = fingerprint, Subtotal = subtotal, TaxTotal = taxTotal,
                    Total = request.DocumentTotal, CreatedAt = DateTimeOffset.UtcNow, Notes = reason
                };
                db.Add(invoice);
                db.AddRange(lines);
            }
            if (variances.Count > 0 && invoice.ApprovalRequestId is null)
            {
                if (reason.Length == 0) throw new ValidationException("Describe the rate or purchase quantity variance.");
                var snapshot = JsonSerializer.SerializeToElement(new
                {
                    invoice.SupplierInvoiceId, invoice.SupplierInvoiceNumber, invoice.Total, fingerprint, reason, variances
                }, Json);
                invoice.ApprovalRequestId = await approvals.Submit(new ApprovalSubmission(
                    "M07SupplierInvoice", invoice.SupplierInvoiceId, branchId, null, actorId,
                    invoice.Total, null, null, null, snapshot), ct)
                    ?? throw new ValidationException("Configure an M02 supplier-invoice variance approval rule before continuing.");
                invoice.Status = "Pending approval";
                db.Add(Activity(tenantId, actorId, "SupplierInvoice", invoice.SupplierInvoiceId,
                    "Match variance submitted", new { invoice.ApprovalRequestId, variances }, DateTimeOffset.UtcNow));
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return InvoiceResult(invoice);
            }
            if (invoice.ApprovalRequestId is { } approvalId)
            {
                var approval = await db.Set<M02ApprovalRequest>().AsNoTracking().SingleOrDefaultAsync(x =>
                    x.RequestId == approvalId && x.SourceType == "M07SupplierInvoice" &&
                    x.SourceId == invoice.SupplierInvoiceId, ct);
                if (approval?.Status != "Approved")
                    return approval?.Status == "Pending" ? InvoiceResult(invoice) :
                        ApplicationResult.Conflict(new { detail = "The variance approval is no longer pending and was not approved." });
                var frozen = await db.Set<M07SupplierInvoiceLine>().Where(x => x.SupplierInvoiceId == invoice.SupplierInvoiceId)
                    .ToDictionaryAsync(x => x.GoodsReceiptLineId!.Value, ct);
                if (frozen.Count != lines.Count || lines.Any(x =>
                    !frozen.TryGetValue(x.GoodsReceiptLineId!.Value, out var original) ||
                    original.GstPercent != x.GstPercent || original.TaxableAmount != x.TaxableAmount ||
                    original.TaxAmount != x.TaxAmount || original.ProductId != x.ProductId ||
                    original.HsnCode != x.HsnCode || original.UnitCode != x.UnitCode))
                    return ApplicationResult.Conflict(new { detail = "Source or tax evidence changed since approval. Review before attempting to post." });
            }

            var eligibleInputs = inputs.Where(x => x.ItcEligible == true).ToArray();
            var cgst = eligibleInputs.Sum(x => x.Cgst);
            var sgst = eligibleInputs.Sum(x => x.Sgst);
            var igst = eligibleInputs.Sum(x => x.Igst);
            var amounts = new Dictionary<string, decimal>
            {
                [M12MappingCodes.Purchases] = invoice.Total - cgst - sgst - igst,
                [M12MappingCodes.InputCgst] = cgst, [M12MappingCodes.InputSgst] = sgst, [M12MappingCodes.InputIgst] = igst
            };
            var mappings = await LedgerMappingResolver.Resolve(db, setup, branchId, branch.Gstin, request.InvoiceDate,
                amounts.Where(x => x.Value > 0).Select(x => x.Key).Append(M12MappingCodes.Payables), ct);
            var narration = $"Supplier invoice {supplierNumber}";
            var journal = amounts.Where(x => x.Value > 0).Select(x => new M12LineDraft(mappings[x.Key], null, branchId,
                order.SiteId, order.SourceSalesOrderId, null, narration, x.Value, 0)).ToList();
            journal.Add(new M12LineDraft(mappings[M12MappingCodes.Payables], order.SupplierPartyId, branchId,
                order.SiteId, order.SourceSalesOrderId, null, narration, 0, invoice.Total));
            var posted = await posting.PostAsync(new M12PostCommand(tenantId, actorId, branchId, request.InvoiceDate,
                "Purchase", "M07", invoice.SupplierInvoiceId, $"M07:{invoice.SupplierInvoiceId}:post",
                narration, journal, false), ct);
            invoice.Number = posted.Number;
            invoice.JournalId = posted.VoucherId;
            invoice.PostedAt = DateTimeOffset.UtcNow;
            invoice.Status = "Posted";
            invoice.Version++;
            db.Add(Activity(tenantId, actorId, "SupplierInvoice", invoice.SupplierInvoiceId, "Posted",
                new { invoice.JournalId, invoice.ApprovalRequestId, invoice.Total }, invoice.PostedAt.Value));
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return InvoiceResult(invoice);
        }
        catch (PostgresException ex) when (IsPostingConflict(ex))
        {
            return ApplicationResult.Conflict(new { detail = "A match or supplier document changed concurrently. Refresh and retry the same submission." });
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pg && IsPostingConflict(pg))
        {
            return ApplicationResult.Conflict(new { detail = "A match or supplier document changed concurrently. Refresh and retry the same submission." });
        }
    }

    private async Task<M07PurchaseOrder?> InvoiceOrder(Guid actorId, Guid id, CancellationToken ct,
        string permission = IM07SupplierInvoices.Permission)
    {
        var order = await db.Set<M07PurchaseOrder>().AsNoTracking().SingleOrDefaultAsync(x => x.PurchaseOrderId == id, ct);
        if (order?.BranchId is null || !await access.CanAccess("M07", actorId,
            permission, order.BranchId, null, order.CreatedByUserId, ct) ||
            !await access.CanAccess("M07", actorId, "global.view_cost", order.BranchId, null,
                order.CreatedByUserId, ct, write: false) ||
            !await access.CanAccess("M07", actorId, "m07.purchase_orders.view", order.BranchId, null,
                order.CreatedByUserId, ct, write: false))
            return null;
        return order;
    }

    private IQueryable<InvoiceMatch> InvoiceMatches(M07PurchaseOrder order) =>
        from receipt in db.Set<M07GoodsReceipt>().AsNoTracking()
        join line in db.Set<M07GoodsReceiptLine>().AsNoTracking()
            on new { receipt.TenantId, receipt.GoodsReceiptId } equals new { line.TenantId, line.GoodsReceiptId }
        join purchase in db.Set<M07PurchaseOrderLine>().AsNoTracking()
            on new { line.TenantId, line.PurchaseOrderLineId } equals new { purchase.TenantId, purchase.PurchaseOrderLineId }
        where receipt.Status == "Posted" && receipt.PurchaseOrderId == order.PurchaseOrderId &&
              receipt.BranchId == order.BranchId && receipt.SupplierPartyId == order.SupplierPartyId &&
              purchase.PurchaseOrderId == order.PurchaseOrderId
        select new InvoiceMatch { Receipt = receipt, ReceiptLine = line, OrderLine = purchase };

    private async Task<(Dictionary<Guid, decimal> ByReceipt, Dictionary<Guid, decimal> ByOrder)> BilledQuantities(
        Guid purchaseOrderId, CancellationToken ct)
    {
        var usage = await (from invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                           join line in db.Set<M07SupplierInvoiceLine>().AsNoTracking()
                               on new { invoice.TenantId, invoice.SupplierInvoiceId } equals new { line.TenantId, line.SupplierInvoiceId }
                           where invoice.PurchaseOrderId == purchaseOrderId &&
                               (invoice.Status == "Posted" || invoice.Status == "Part-paid" || invoice.Status == "Paid")
                           select new { line.GoodsReceiptLineId, line.PurchaseOrderLineId, line.Quantity }).ToListAsync(ct);
        return (usage.Where(x => x.GoodsReceiptLineId.HasValue).GroupBy(x => x.GoodsReceiptLineId!.Value)
                .ToDictionary(x => x.Key, x => x.Sum(y => y.Quantity)),
            usage.Where(x => x.PurchaseOrderLineId.HasValue).GroupBy(x => x.PurchaseOrderLineId!.Value)
                .ToDictionary(x => x.Key, x => x.Sum(y => y.Quantity)));
    }

    private static void ValidateInvoice(M07SupplierInvoiceSubmission input)
    {
        if (input.SubmissionId == Guid.Empty || string.IsNullOrWhiteSpace(input.SupplierInvoiceNumber) ||
            input.SupplierInvoiceNumber.Trim().Length > 80 || input.InvoiceDate == default ||
            input.DueDate < input.InvoiceDate || input.VarianceReason?.Length > 2000 ||
            input.PlaceOfSupplyStateCode?.Trim() is not { Length: 2 } state || !state.All(char.IsAsciiDigit) ||
            !ValidAmount(input.DocumentTotal) || input.DocumentTotal == 0 ||
            input.Lines is not { Length: > 0 and <= 100 } ||
            input.Lines.Any(x => x is null || x.GoodsReceiptLineId == Guid.Empty || x.ItcEligible is null ||
                x.Quantity is <= 0 or > 999999999999999m || decimal.Round(x.Quantity, 3) != x.Quantity ||
                x.Rate is <= 0 or > 99999999999999m || decimal.Round(x.Rate, 4) != x.Rate ||
                !ValidAmount(x.Cgst) || !ValidAmount(x.Sgst) || !ValidAmount(x.Igst)) ||
            input.Lines.Select(x => x.GoodsReceiptLineId).Distinct().Count() != input.Lines.Length)
            throw new ValidationException("Enter a valid supplier document, place of supply, amount and 1–100 distinct receipt matches with an ITC decision.");
    }

    private static bool ValidAmount(decimal value) => value is >= 0 and <= 9999999999999999m && RoundMoney(value) == value;
    private static decimal Normalize(decimal value) =>
        decimal.Parse(value.ToString("G29", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
    private static decimal RoundMoney(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
    private static decimal Available(M07GoodsReceiptLine line, decimal billed) =>
        SupplierSettlementPolicy.RemainingAcceptedQuantity(line.ReceivedQuantity, line.DamagedQuantity, line.ShortQuantity, billed);
    private static bool IsPostingConflict(PostgresException error) =>
        error.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.UniqueViolation or PostgresErrorCodes.DeadlockDetected;

    private static ApplicationResult InvoiceResult(M07SupplierInvoice invoice) => ApplicationResult.Ok(new
    {
        invoice.SupplierInvoiceId, invoice.Number, invoice.Status, invoice.Subtotal, invoice.TaxTotal,
        invoice.Total, invoice.JournalId, invoice.ApprovalRequestId, invoice.Version
    });

    private sealed class InvoiceMatch
    {
        public required M07GoodsReceipt Receipt { get; init; }
        public required M07GoodsReceiptLine ReceiptLine { get; init; }
        public required M07PurchaseOrderLine OrderLine { get; init; }
    }
}
