using System.Data;
using Berynx.Application.Gst;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Gst;
using Berynx.Domain.Gst.Policies;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Procurement;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Gst;

public sealed partial class EfGstReadStore(BerynxDbContext db, ITenantModuleAccess access) : IGstReadStore
{
    public async Task<object> GetWorkspace(Guid userId, DateOnly periodStart, CancellationToken ct)
    {
        var periodEnd = GstFilingPolicy.MonthEnd(periodStart);
        var scopes = await access.Scopes(userId, "m13.gst.view", ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var outward = await GstOutwardSources.Read(db, periodStart, periodEnd, scopes, ct);
        var invoiceIds = outward.Movements.Where(x => x.Kind == "Invoice").Select(x => x.DocumentId).Distinct().ToArray();
        var reviewed = await ReviewedExceptions(db, db.Set<M10Invoice>().Where(x => invoiceIds.Contains(x.InvoiceId)),
            periodStart).ToListAsync(ct);
        var totals = outward.Totals;
        var period = await db.Set<M13GstPeriod>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PeriodStart == periodStart, ct);
        var blocking = outward.Exceptions.Length;
        var readiness = GstFilingPolicy.ReadinessPercent(outward.Checks, outward.Checks - blocking);
        var purchaseTax = await PurchaseTaxSources(db, periodStart, periodEnd, scopes).ToListAsync(ct);
        var purchaseExportScopes = await access.Scopes(userId, "m13.gst.export", ct);
        var reviewAsOf = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var reviewQuery = OutstandingPurchaseTaxReview(db, reviewAsOf, scopes);
        var reviewCount = await reviewQuery.CountAsync(ct);
        var reviewItems = await reviewQuery.OrderBy(x => x.InvoiceDate).ThenBy(x => x.SupplierInvoiceId).Take(100).ToListAsync(ct);
        return new
        {
            periodStart,
            periodEnd,
            status = period?.Status ?? "Open",
            readinessPercent = readiness,
            blockingErrors = blocking,
            canExportOutward = IntersectBranchScopes(scopes, purchaseExportScopes).Count > 0,
            invoices = outward.Invoices.Select(x => new
            {
                x.InvoiceId, x.Number, x.InvoiceDate, x.CustomerNameSnapshot, x.CustomerGstinSnapshot,
                x.PlaceOfSupplyStateCode, x.BranchGstinSnapshot, x.TaxableAmount, x.CgstAmount, x.SgstAmount,
                x.IgstAmount, x.EInvoiceStatus, x.Irn
            }),
            lines = GstOutwardSources.SignedInvoiceLines(outward),
            postedInvoiceCharges = GstOutwardSources.SignedInvoiceCharges(outward),
            outwardMovements = outward.Movements,
            exceptions = outward.Exceptions,
            reviewedExceptions = reviewed,
            outwardTax = totals,
            itc = new
            {
                eligible = purchaseTax.Sum(x => x.BookedEligibleTax),
                ineligible = purchaseTax.Sum(x => x.BookedIneligibleTax),
                reverseCharge = (decimal?)null,
                sources = purchaseTax,
                canExport = IntersectBranchScopes(scopes, purchaseExportScopes).Count > 0,
                agedUnpaidReview = new { asOf = reviewAsOf, total = reviewCount, rows = reviewItems },
                status = "Booked forward-charge purchase tax from matched supplier bills and their reversals. Review statutory eligibility separately."
            },
            gstr3b = new { outputTax = totals.Total, inputTaxCredit = (decimal?)null, netPayable = (decimal?)null },
            externalPortalFiling = false
        };
    }

    internal static IQueryable<ReviewedGstException> ReviewedExceptions(BerynxDbContext db,
        IQueryable<M10Invoice> visibleInvoices, DateOnly periodStart) =>
        from review in db.Set<M13ExceptionReview>().AsNoTracking()
        join invoice in visibleInvoices on new { review.TenantId, review.InvoiceId }
            equals new { invoice.TenantId, invoice.InvoiceId }
        where review.PeriodStart == periodStart
        select new ReviewedGstException(review.InvoiceId, review.ExceptionCode, review.ReviewNote, review.ReviewedAt);

    internal sealed record ReviewedGstException(Guid InvoiceId, string ExceptionCode, string ReviewNote, DateTimeOffset ReviewedAt);

    internal static IQueryable<GstPurchaseTaxRow> PurchaseTaxSources(BerynxDbContext db, DateOnly start, DateOnly end,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var vouchers = ScopedPurchaseVouchers(db, scopes).Where(v => v.VoucherDate >= start && v.VoucherDate <= end);

        return from voucher in vouchers
               join invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                   on new { voucher.TenantId, Id = voucher.SourceEntityId }
                   equals new { invoice.TenantId, Id = (Guid?)invoice.SupplierInvoiceId }
               join original in db.Set<M12Voucher>().AsNoTracking()
                   on new { invoice.TenantId, Id = invoice.JournalId }
                   equals new { original.TenantId, Id = (Guid?)original.VoucherId }
               join line in db.Set<M07SupplierInvoiceLine>().AsNoTracking()
                   on new { invoice.TenantId, invoice.SupplierInvoiceId }
                   equals new { line.TenantId, line.SupplierInvoiceId }
               join po in db.Set<M07PurchaseOrder>().AsNoTracking()
                   on new { invoice.TenantId, Id = invoice.PurchaseOrderId, invoice.SupplierPartyId, BranchId = (Guid?)voucher.BranchId }
                   equals new { po.TenantId, Id = (Guid?)po.PurchaseOrderId, po.SupplierPartyId, po.BranchId } into orders
               from purchaseOrder in orders.DefaultIfEmpty()
               where invoice.SubmissionFingerprint != null && invoice.PostedAt != null &&
                     original.VoucherId == (voucher.ReversalOfVoucherId ?? voucher.VoucherId) &&
                     original.SourceModule == "M07" && original.VoucherType == "Purchase" && original.Status == "Posted" &&
                     original.SourceEntityId == invoice.SupplierInvoiceId && original.BranchId == voucher.BranchId &&
                     original.ReversalOfVoucherId == null && original.VoucherDate == invoice.InvoiceDate &&
                     original.TotalDebit == invoice.Total && original.TotalCredit == invoice.Total &&
                     voucher.TotalDebit == original.TotalDebit && voucher.TotalCredit == original.TotalCredit &&
                     line.GoodsReceiptLineId != null && !line.ReverseCharge
               group line by new { invoice.SupplierInvoiceId, invoice.SupplierInvoiceNumber, invoice.PurchaseOrderId,
                   SupplierName = purchaseOrder == null ? "" : purchaseOrder.SupplierNameSnapshot, invoice.InvoiceDate,
                   voucher.VoucherId, voucher.Number, voucher.VoucherDate, voucher.BranchId, voucher.ReversalOfVoucherId } into bill
               orderby bill.Key.VoucherDate, bill.Key.SupplierInvoiceNumber, bill.Key.VoucherId
               select new GstPurchaseTaxRow(bill.Key.SupplierInvoiceId, bill.Key.SupplierInvoiceNumber,
                   bill.Key.PurchaseOrderId, bill.Key.SupplierName, bill.Key.InvoiceDate, bill.Key.VoucherId, bill.Key.Number, bill.Key.VoucherDate, bill.Key.BranchId,
                   bill.Key.ReversalOfVoucherId != null,
                   bill.Sum(line => line.ItcEligible ? line.TaxAmount : 0) * (bill.Key.ReversalOfVoucherId == null ? 1 : -1),
                   bill.Sum(line => line.ItcEligible ? 0 : line.TaxAmount) * (bill.Key.ReversalOfVoucherId == null ? 1 : -1));
    }

    internal static IQueryable<PurchaseTaxReview> OutstandingPurchaseTaxReview(BerynxDbContext db, DateOnly today,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var cutoff = today.AddDays(-180);
        return from voucher in ScopedPurchaseVouchers(db, scopes)
               join invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
                   on new { voucher.TenantId, Id = (Guid?)voucher.VoucherId } equals new { invoice.TenantId, Id = invoice.JournalId }
               where voucher.SourceEntityId == invoice.SupplierInvoiceId && voucher.ReversalOfVoucherId == null &&
                     voucher.VoucherDate == invoice.InvoiceDate && voucher.TotalDebit == invoice.Total && voucher.TotalCredit == invoice.Total &&
                     invoice.InvoiceDate < cutoff && invoice.PaidAmount < invoice.Total && invoice.SubmissionFingerprint != null &&
                     invoice.PostedAt != null && (invoice.Status == "Posted" || invoice.Status == "Part-paid") &&
                     !db.Set<M12Voucher>().Any(x => x.TenantId == voucher.TenantId && x.ReversalOfVoucherId == voucher.VoucherId && x.Status == "Posted") &&
                     db.Set<M07SupplierInvoiceLine>().Any(x => x.TenantId == invoice.TenantId &&
                         x.SupplierInvoiceId == invoice.SupplierInvoiceId && x.ItcEligible && x.TaxAmount > 0 &&
                         x.GoodsReceiptLineId != null && !x.ReverseCharge)
               select new PurchaseTaxReview { SupplierInvoiceId = invoice.SupplierInvoiceId, SupplierInvoiceNumber = invoice.SupplierInvoiceNumber,
                   InvoiceDate = invoice.InvoiceDate, PurchaseOrderId = invoice.PurchaseOrderId };
    }

    private static IQueryable<M12Voucher> ScopedPurchaseVouchers(BerynxDbContext db, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var vouchers = db.Set<M12Voucher>().AsNoTracking().Where(v => v.Status == "Posted" && v.SourceModule == "M07" && v.VoucherType == "Purchase");
        if (scopes.Any(x => x.ScopeType == "All")) return vouchers;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        return vouchers.Where(v => branches.Contains(v.BranchId));
    }

    internal sealed class PurchaseTaxReview
    {
        public Guid SupplierInvoiceId { get; init; }
        public required string SupplierInvoiceNumber { get; init; }
        public DateOnly InvoiceDate { get; init; }
        public Guid? PurchaseOrderId { get; init; }
    }

    public async Task<GstPurchaseTaxRow[]> ExportPurchaseTax(Guid userId, DateOnly periodStart, int maxRows, CancellationToken ct)
    {
        var view = await access.Scopes(userId, "m13.gst.view", ct);
        var export = await access.Scopes(userId, "m13.gst.export", ct);
        return await PurchaseTaxSources(db, periodStart, GstFilingPolicy.MonthEnd(periodStart),
            IntersectBranchScopes(view, export)).Take(maxRows).ToArrayAsync(ct);
    }

    internal static IReadOnlyList<(string ScopeType, Guid? ScopeId)> IntersectBranchScopes(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> view,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> export)
    {
        var viewBranches = view.Where(x => x.ScopeType is "All" || x.ScopeType == "Branch" && x.ScopeId.HasValue).ToArray();
        var exportBranches = export.Where(x => x.ScopeType is "All" || x.ScopeType == "Branch" && x.ScopeId.HasValue).ToArray();
        if (viewBranches.Any(x => x.ScopeType == "All")) return exportBranches;
        if (exportBranches.Any(x => x.ScopeType == "All")) return viewBranches;
        return viewBranches.Intersect(exportBranches).ToArray();
    }

    public async Task<object> ExportGstr1(Guid userId, DateOnly periodStart, CancellationToken ct)
    {
        var periodEnd = GstFilingPolicy.MonthEnd(periodStart);
        var view = await access.Scopes(userId, "m13.gst.view", ct);
        var export = await access.Scopes(userId, "m13.gst.export", ct);
        var scopes = IntersectBranchScopes(view, export);
        if (scopes.Count == 0)
            throw new UnauthorizedAccessException("GST view and export access must cover a common branch.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var outward = await GstOutwardSources.Read(db, periodStart, periodEnd, scopes, ct);
        if (outward.Exceptions.Length > 0)
            throw new System.ComponentModel.DataAnnotations.ValidationException(
                "Resolve GST readiness errors for the selected month before downloading the extract.");
        var linesByInvoice = outward.Lines.ToLookup(line => line.InvoiceId);
        return new
        {
            format = "Berynx GSTR-1 extract; not validated against the current GST Offline Tool schema",
            periodStart,
            periodEnd,
            outwardTax = outward.Totals,
            outwardMovements = outward.Movements,
            postedInvoiceTaxLines = GstOutwardSources.SignedInvoiceLines(outward),
            postedInvoiceCharges = GstOutwardSources.SignedInvoiceCharges(outward),
            b2b = outward.Invoices.Select(invoice => new
            {
                invoiceNumber = invoice.Number,
                invoiceDate = invoice.InvoiceDate,
                recipientGstin = invoice.CustomerGstinSnapshot,
                placeOfSupply = invoice.PlaceOfSupplyStateCode,
                taxableValue = invoice.TaxableAmount,
                cgst = invoice.CgstAmount,
                sgst = invoice.SgstAmount,
                igst = invoice.IgstAmount,
                lines = linesByInvoice[invoice.InvoiceId].Select(x => new
                {
                    x.HsnCodeSnapshot, x.ProductNameSnapshot, x.Quantity,
                    x.TaxableAmount, x.TaxPercent, x.CgstAmount, x.SgstAmount, x.IgstAmount
                })
            }),
            warnings = new[] { "B2CL/B2CS, exempt, document-series and portal schema validation are not implemented. Credit/debit notes and reversals are included as internal outward movements." }
        };
    }

    private static IQueryable<M10Invoice> ApplyBranchScope(
        IQueryable<M10Invoice> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }
}
