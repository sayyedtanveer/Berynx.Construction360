using Berynx.Application.Gst;
using Berynx.Domain.Accounting;
using Berynx.Domain.Gst.Policies;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Gst;

internal static class GstOutwardSources
{
    internal sealed record InvoicePosting(M10Invoice Invoice, M12Voucher Voucher);
    internal sealed record NotePosting(M11Note Note, M12Voucher Voucher, Guid? InvoiceId, string? InvoiceNumber);
    internal sealed record OutwardException(Guid? InvoiceId, string Code, string Severity, Guid? NoteId = null, Guid? VoucherId = null);
    internal sealed record PeriodEvidence(M10Invoice[] Invoices, M10InvoiceLine[] Lines, GstOutwardMovement[] Movements,
        OutwardException[] Exceptions, int Checks, M10InvoiceCharge[] Charges)
    {
        internal OutwardTaxTotals Totals => new(Movements.Sum(x => x.Taxable), Movements.Sum(x => x.Cgst),
            Movements.Sum(x => x.Sgst), Movements.Sum(x => x.Igst));
    }

    internal sealed record OutwardTaxTotals(decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst)
    {
        public decimal Total => Cgst + Sgst + Igst;
    }

    internal sealed record PostedInvoiceTaxLine(Guid InvoiceId, string ProductNameSnapshot, string HsnCodeSnapshot,
        string UnitCodeSnapshot, decimal TaxPercent, Guid VoucherId, Guid? ReversalOfVoucherId, decimal Quantity, decimal TaxableAmount,
        decimal CgstAmount, decimal SgstAmount, decimal IgstAmount);

    internal sealed record PostedInvoiceCharge(Guid InvoiceId, Guid ChargeId, string Description, string SacCode,
        decimal TaxPercent, Guid VoucherId, Guid? ReversalOfVoucherId, decimal TaxableAmount,
        decimal CgstAmount, decimal SgstAmount, decimal IgstAmount);

    internal static PostedInvoiceTaxLine[] SignedInvoiceLines(PeriodEvidence evidence)
    {
        var linesByInvoice = evidence.Lines.ToLookup(line => line.InvoiceId);
        return evidence.Movements.Where(x => x.Kind == "Invoice").SelectMany(movement =>
        {
            var sign = movement.ReversalOfVoucherId.HasValue ? -1 : 1;
            return linesByInvoice[movement.DocumentId].Select(line => new PostedInvoiceTaxLine(
                line.InvoiceId, line.ProductNameSnapshot, line.HsnCodeSnapshot, line.UnitCodeSnapshot, line.TaxPercent,
                movement.VoucherId, movement.ReversalOfVoucherId, line.Quantity * sign, line.TaxableAmount * sign,
                line.CgstAmount * sign, line.SgstAmount * sign, line.IgstAmount * sign));
        }).ToArray();
    }

    internal static PostedInvoiceCharge[] SignedInvoiceCharges(PeriodEvidence evidence)
    {
        var chargesByInvoice = evidence.Charges.ToLookup(charge => charge.InvoiceId);
        return evidence.Movements.Where(x => x.Kind == "Invoice").SelectMany(movement =>
        {
            var sign = movement.ReversalOfVoucherId.HasValue ? -1 : 1;
            return chargesByInvoice[movement.DocumentId].Where(charge => !charge.IsWaived).Select(charge => new PostedInvoiceCharge(
                charge.InvoiceId, charge.InvoiceChargeId, charge.Description, charge.SacCode, charge.TaxPercent,
                movement.VoucherId, movement.ReversalOfVoucherId, charge.TaxableAmount * sign,
                charge.CgstAmount * sign, charge.SgstAmount * sign, charge.IgstAmount * sign));
        }).ToArray();
    }

    internal static async Task<PeriodEvidence> Read(BerynxDbContext db, DateOnly start, DateOnly end,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var vouchers = PeriodVouchers(db, start, end, scopes);
        var invoicePostings = await InvoicePostings(db, vouchers).ToArrayAsync(ct);
        var notePostings = await NotePostings(db, vouchers).ToArrayAsync(ct);
        var originals = invoicePostings.Where(x => !x.Voucher.ReversalOfVoucherId.HasValue)
            .Select(x => x.Invoice).OrderBy(x => x.InvoiceDate).ThenBy(x => x.InvoiceId).ToArray();
        var invoiceIds = invoicePostings.Select(x => x.Invoice.InvoiceId).Distinct().ToArray();
        var lines = await db.Set<M10InvoiceLine>().AsNoTracking().Where(x => invoiceIds.Contains(x.InvoiceId))
            .OrderBy(x => x.InvoiceLineId).ToArrayAsync(ct);
        var charges = await db.Set<M10InvoiceCharge>().AsNoTracking().Where(x => invoiceIds.Contains(x.InvoiceId) && !x.IsWaived)
            .OrderBy(x => x.InvoiceChargeId).ToArrayAsync(ct);
        var movements = invoicePostings.Select(ToMovement).Concat(notePostings.Select(ToMovement))
            .OrderBy(x => x.VoucherDate).ThenBy(x => x.VoucherNumber).ThenBy(x => x.VoucherId).ToArray();
        var matchedIds = movements.Select(x => x.VoucherId).ToArray();
        var unmatched = await vouchers.Where(x => !matchedIds.Contains(x.VoucherId))
            .OrderBy(x => x.VoucherDate).ThenBy(x => x.VoucherId).Select(x => new { x.VoucherId, x.Number }).ToArrayAsync(ct);

        var exceptions = new List<OutwardException>();
        foreach (var invoice in originals)
            exceptions.AddRange(GstFilingPolicy.InvoiceErrors(invoice.Number, invoice.CustomerGstinSnapshot,
                invoice.PlaceOfSupplyStateCode, invoice.EInvoiceStatus, invoice.Irn)
                .Select(code => new OutwardException(invoice.InvoiceId, code, "Error")));
        foreach (var line in lines.Where(x => string.IsNullOrWhiteSpace(x.HsnCodeSnapshot)))
            exceptions.Add(new(line.InvoiceId, $"Missing HSN: {line.ProductNameSnapshot}", "Error"));
        var creditNotes = notePostings.Where(x => x.Note.NoteType == "CreditNote").ToArray();
        foreach (var note in creditNotes.Where(x => x.InvoiceId == null))
            exceptions.Add(new(null, "Credit note has no verified source invoice reference", "Error", note.Note.NoteId));
        foreach (var voucher in unmatched)
            exceptions.Add(new(null, $"Outward voucher {voucher.Number} has no matching posted document", "Error", VoucherId: voucher.VoucherId));

        return new(originals, lines, movements, exceptions.ToArray(),
            originals.Length * 4 + lines.Length + creditNotes.Length + matchedIds.Length + unmatched.Length, charges);
    }

    internal static IQueryable<M12Voucher> PeriodVouchers(BerynxDbContext db, DateOnly start, DateOnly end,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var query = db.Set<M12Voucher>().AsNoTracking().Where(x => x.Status == "Posted" &&
            x.VoucherDate >= start && x.VoucherDate <= end && (x.SourceModule == "M10" && x.VoucherType == "Sales" ||
                x.SourceModule == "M11" && (x.VoucherType == "CreditNote" || x.VoucherType == "DebitNote")));
        if (scopes.Any(scope => scope.ScopeType == "All")) return query;
        var branches = scopes.Where(scope => scope.ScopeType == "Branch" && scope.ScopeId.HasValue)
            .Select(scope => scope.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    internal static IQueryable<InvoicePosting> InvoicePostings(BerynxDbContext db, IQueryable<M12Voucher> period) =>
        from movement in period
        where movement.SourceModule == "M10" && movement.VoucherType == "Sales"
        join original in db.Set<M12Voucher>().AsNoTracking()
            on new { movement.TenantId, movement.BranchId, Id = movement.ReversalOfVoucherId ?? movement.VoucherId }
            equals new { original.TenantId, original.BranchId, Id = original.VoucherId }
        join invoice in db.Set<M10Invoice>().AsNoTracking()
            on new { original.TenantId, original.BranchId, Id = original.SourceEntityId }
            equals new { invoice.TenantId, invoice.BranchId, Id = (Guid?)invoice.InvoiceId }
        where original.Status == "Posted" && original.ReversalOfVoucherId == null && original.SourceModule == "M10" &&
              original.VoucherType == "Sales" && movement.SourceEntityId == invoice.InvoiceId &&
              invoice.PostedAt != null && invoice.VoucherId == original.VoucherId && original.VoucherDate == invoice.InvoiceDate &&
              original.TotalDebit == invoice.TotalAmount && original.TotalCredit == invoice.TotalAmount &&
              movement.TotalDebit == original.TotalDebit && movement.TotalCredit == original.TotalCredit
        select new InvoicePosting(invoice, movement);

    internal static IQueryable<NotePosting> NotePostings(BerynxDbContext db, IQueryable<M12Voucher> period) =>
        from movement in period
        where movement.SourceModule == "M11" && (movement.VoucherType == "CreditNote" || movement.VoucherType == "DebitNote")
        join original in db.Set<M12Voucher>().AsNoTracking()
            on new { movement.TenantId, movement.BranchId, Id = movement.ReversalOfVoucherId ?? movement.VoucherId }
            equals new { original.TenantId, original.BranchId, Id = original.VoucherId }
        join note in db.Set<M11Note>().AsNoTracking()
            on new { original.TenantId, original.BranchId, Id = original.SourceEntityId }
            equals new { note.TenantId, note.BranchId, Id = (Guid?)note.NoteId }
        join reference in VerifiedInvoiceReferences(db)
            on new { note.TenantId, note.BranchId, note.CustomerPartyId, Id = note.InvoiceId }
            equals new { reference.TenantId, reference.BranchId, reference.CustomerPartyId, Id = (Guid?)reference.InvoiceId } into references
        from invoice in references.DefaultIfEmpty()
        where original.Status == "Posted" && original.ReversalOfVoucherId == null && original.SourceModule == "M11" &&
              original.VoucherType == note.NoteType && movement.VoucherType == note.NoteType && movement.SourceEntityId == note.NoteId &&
              note.PostedAt != null && note.VoucherId == original.VoucherId && original.VoucherDate == note.NoteDate &&
              original.TotalDebit == note.TotalAmount && original.TotalCredit == note.TotalAmount &&
              movement.TotalDebit == original.TotalDebit && movement.TotalCredit == original.TotalCredit
        select new NotePosting(note, movement, invoice == null ? null : invoice.InvoiceId, invoice == null ? null : invoice.Number);

    private static IQueryable<M10Invoice> VerifiedInvoiceReferences(BerynxDbContext db) =>
        from invoice in db.Set<M10Invoice>().AsNoTracking()
        join voucher in db.Set<M12Voucher>().AsNoTracking()
            on new { invoice.TenantId, invoice.BranchId, Id = invoice.VoucherId }
            equals new { voucher.TenantId, voucher.BranchId, Id = (Guid?)voucher.VoucherId }
        where invoice.PostedAt != null && voucher.Status == "Posted" && voucher.ReversalOfVoucherId == null &&
              voucher.SourceModule == "M10" && voucher.VoucherType == "Sales" && voucher.SourceEntityId == invoice.InvoiceId &&
              voucher.VoucherDate == invoice.InvoiceDate && voucher.TotalDebit == invoice.TotalAmount &&
              voucher.TotalCredit == invoice.TotalAmount
        select invoice;

    internal static GstOutwardMovement ToMovement(InvoicePosting source)
    {
        var (invoice, voucher) = source;
        var sign = voucher.ReversalOfVoucherId.HasValue ? -1 : 1;
        return new(invoice.InvoiceId, invoice.Number, "Invoice", invoice.InvoiceId, invoice.Number, voucher.BranchId,
            voucher.VoucherId, voucher.Number, voucher.VoucherDate, voucher.ReversalOfVoucherId,
            invoice.TaxableAmount * sign, invoice.CgstAmount * sign, invoice.SgstAmount * sign, invoice.IgstAmount * sign,
            invoice.CustomerNameSnapshot, invoice.CustomerGstinSnapshot, invoice.PlaceOfSupplyStateCode);
    }

    internal static GstOutwardMovement ToMovement(NotePosting source)
    {
        var (note, voucher, invoiceId, invoiceNumber) = source;
        var sign = note.NoteType == "CreditNote" ? -1 : 1;
        if (voucher.ReversalOfVoucherId.HasValue) sign = -sign;
        return new(note.NoteId, note.Number, note.NoteType, invoiceId, invoiceNumber, voucher.BranchId,
            voucher.VoucherId, voucher.Number, voucher.VoucherDate, voucher.ReversalOfVoucherId,
            note.TaxableAmount * sign, note.CgstAmount * sign, note.SgstAmount * sign, note.IgstAmount * sign);
    }
}
