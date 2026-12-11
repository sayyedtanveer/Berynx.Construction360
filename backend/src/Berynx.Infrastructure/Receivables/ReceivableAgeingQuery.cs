using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Receivables;

internal static class ReceivableAgeingQuery
{
    internal static IQueryable<EfReceivablesReadStore.OpenInvoice> Build(BerynxDbContext db, DateOnly asOf,
        Guid? customerId, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        bool onlyPastDue = false)
    {
        var posted = ActiveOriginals(db, asOf);
        var invoices = db.Set<M10Invoice>().AsNoTracking().Where(x => x.InvoiceDate <= asOf);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue)
                .Select(x => x.ScopeId!.Value).ToArray();
            invoices = invoices.Where(x => branches.Contains(x.BranchId));
        }
        if (customerId is { } customer) invoices = invoices.Where(x => x.CustomerPartyId == customer);
        if (branchId is { } branch) invoices = invoices.Where(x => x.BranchId == branch);
        if (onlyPastDue) invoices = invoices.Where(x => x.DueDate < asOf);

        var receiptAllocations =
            from allocation in db.Set<M11ReceiptAllocation>().AsNoTracking()
            join receipt in db.Set<M11Receipt>().AsNoTracking()
                on new { allocation.TenantId, allocation.ReceiptId } equals new { receipt.TenantId, receipt.ReceiptId }
            join voucher in posted on new { receipt.TenantId, receipt.VoucherId }
                equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
            where voucher.BranchId == receipt.BranchId && voucher.SourceModule == "M11" &&
                  voucher.SourceEntityId == receipt.ReceiptId && voucher.VoucherType == "Receipt"
            select new { allocation.TenantId, allocation.InvoiceId, receipt.BranchId, receipt.CustomerPartyId, allocation.Amount };

        var notes =
            from note in db.Set<M11Note>().AsNoTracking()
            join voucher in posted on new { note.TenantId, note.VoucherId }
                equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
            where note.InvoiceId != null && voucher.BranchId == note.BranchId && voucher.SourceModule == "M11" &&
                  voucher.SourceEntityId == note.NoteId && voucher.VoucherType == note.NoteType &&
                  (note.NoteType == "DebitNote" || note.NoteType == "CreditNote")
            select new { note.TenantId, note.InvoiceId, note.BranchId, note.CustomerPartyId,
                Amount = note.NoteType == "DebitNote" ? note.TotalAmount : -note.TotalAmount };

        var writeOffs =
            from receipt in db.Set<M11Receipt>().AsNoTracking()
            join voucher in posted on new { receipt.TenantId, VoucherId = receipt.WriteOffVoucherId }
                equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
            where receipt.WriteOffInvoiceId != null && voucher.BranchId == receipt.BranchId &&
                  voucher.SourceModule == "M11" && voucher.SourceEntityId == receipt.ReceiptId && voucher.VoucherType == "Journal"
            select new { receipt.TenantId, receipt.WriteOffInvoiceId, receipt.BranchId, receipt.CustomerPartyId,
                Amount = receipt.WrittenOffAmount ?? 0m };

        return from invoice in invoices
               join voucher in posted on new { invoice.TenantId, invoice.VoucherId }
                   equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
               where voucher.BranchId == invoice.BranchId && voucher.SourceModule == "M10" &&
                     voucher.SourceEntityId == invoice.InvoiceId && voucher.VoucherType == "Sales"
               let paid = receiptAllocations.Where(x => x.TenantId == invoice.TenantId && x.InvoiceId == invoice.InvoiceId &&
                   x.CustomerPartyId == invoice.CustomerPartyId && x.BranchId == invoice.BranchId).Sum(x => x.Amount)
               let adjusted = notes.Where(x => x.TenantId == invoice.TenantId && x.InvoiceId == invoice.InvoiceId &&
                   x.CustomerPartyId == invoice.CustomerPartyId && x.BranchId == invoice.BranchId).Sum(x => x.Amount)
               let cleared = writeOffs.Where(x => x.TenantId == invoice.TenantId && x.WriteOffInvoiceId == invoice.InvoiceId &&
                   x.CustomerPartyId == invoice.CustomerPartyId && x.BranchId == invoice.BranchId).Sum(x => x.Amount)
               let remaining = invoice.TotalAmount + adjusted - paid - cleared
               where remaining > 0
               orderby invoice.DueDate, invoice.InvoiceId
               select new EfReceivablesReadStore.OpenInvoice(invoice.InvoiceId, invoice.Number, invoice.InvoiceDate,
                   invoice.DueDate, invoice.BranchId, invoice.CustomerNameSnapshot, invoice.TotalAmount, remaining);
    }

    private static IQueryable<M12Voucher> ActiveOriginals(BerynxDbContext db, DateOnly asOf)
    {
        var post = db.Set<M12Voucher>().AsNoTracking()
            .Where(x => x.Status == "Posted" && x.VoucherDate <= asOf);
        return post.Where(original => original.ReversalOfVoucherId == null &&
            !post.Any(reversal => reversal.TenantId == original.TenantId && reversal.BranchId == original.BranchId &&
                reversal.SourceModule == original.SourceModule && reversal.SourceEntityId == original.SourceEntityId &&
                reversal.VoucherType == original.VoucherType && reversal.ReversalOfVoucherId == original.VoucherId));
    }
}
