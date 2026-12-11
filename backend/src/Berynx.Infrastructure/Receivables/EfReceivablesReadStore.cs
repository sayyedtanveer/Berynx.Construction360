using Berynx.Domain.Accounting;
using Berynx.Application.Receivables;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Receivables;

public sealed partial class EfReceivablesReadStore(BerynxDbContext db) : IReceivablesReadStore
{
    public async Task<object> GetReceiptOptionsAsync(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var tenantRow = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenantRow);
        var branches = setup.Branches
            .Where(branch => scopes.Any(scope => scope.ScopeType == "All" ||
                scope.ScopeType == "Branch" && scope.ScopeId == branch.Id))
            .Select(branch => new { branch.Id, branch.Name, branch.Gstin })
            .ToArray();
        var customers = await (
            from party in db.Set<M03Party>().AsNoTracking()
            join role in db.Set<M03PartyRole>().AsNoTracking()
                on new { party.TenantId, party.PartyId } equals new { role.TenantId, role.PartyId }
            where party.IsActive && role.RoleCode == "Customer"
            orderby party.TradeName ?? party.LegalName
            select new
            {
                party.PartyId,
                party.LegalName,
                party.TradeName,
                party.Gstin
            }).Take(500).ToListAsync(ct);
        return new { branches, customers };
    }

    public async Task<object> GetOpenInvoicesAsync(
        Guid customerId, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
        => new { items = await ReadOpenInvoices(db, customerId, branchId, scopes, ct) };

    public sealed record OpenInvoice(Guid InvoiceId, string Number, DateOnly InvoiceDate, DateOnly? DueDate,
        Guid BranchId, string CustomerNameSnapshot, decimal TotalAmount, decimal Outstanding);

    public static async Task<OpenInvoice[]> ReadOpenInvoices(BerynxDbContext db, Guid? customerId, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct, DateOnly? overdueOn = null,
        Guid[]? invoiceBranches = null)
    {
        var query = db.Set<M10Invoice>().AsNoTracking()
            .Where(x => x.Status == "Posted");
        if (customerId is { } customer) query = query.Where(x => x.CustomerPartyId == customer);
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        if (overdueOn is { } day) query = query.Where(x => x.DueDate < day);
        if (invoiceBranches is not null) query = query.Where(x => invoiceBranches.Contains(x.BranchId));
        query = ApplyBranchScope(query, scopes);

        var invoices = await query.Select(x => new
        {
            x.InvoiceId, x.Number, x.InvoiceDate, x.DueDate, x.BranchId,
            x.CustomerPartyId, x.CustomerNameSnapshot, x.TotalAmount
        }).ToListAsync(ct);
        var invoiceIds = invoices.Select(x => x.InvoiceId).ToArray();

        var allocations = await (
            from alloc in db.Set<M11ReceiptAllocation>().AsNoTracking()
            join receipt in db.Set<M11Receipt>().AsNoTracking()
                on new { alloc.TenantId, alloc.ReceiptId } equals new { receipt.TenantId, receipt.ReceiptId }
            where receipt.Status == "Posted" && invoiceIds.Contains(alloc.InvoiceId)
            group alloc by alloc.InvoiceId into g
            select new { InvoiceId = g.Key, Amount = g.Sum(x => x.Amount) })
            .ToDictionaryAsync(x => x.InvoiceId, x => x.Amount, ct);

        var writeOffs = await db.Set<M11Receipt>().AsNoTracking()
            .Where(x => x.WriteOffVoucherId != null && x.WriteOffInvoiceId != null && invoiceIds.Contains(x.WriteOffInvoiceId.Value))
            .GroupBy(x => x.WriteOffInvoiceId!.Value)
            .Select(g => new { InvoiceId = g.Key, Amount = g.Sum(x => x.WrittenOffAmount ?? 0m) })
            .ToDictionaryAsync(x => x.InvoiceId, x => x.Amount, ct);
        var linkedNotes = await db.Set<M11Note>().AsNoTracking()
            .Where(x => x.InvoiceId != null && invoiceIds.Contains(x.InvoiceId.Value) && x.Status == "Posted")
            .GroupBy(x => new { InvoiceId = x.InvoiceId!.Value, x.NoteType })
            .Select(g => new { g.Key.InvoiceId, g.Key.NoteType, Total = g.Sum(x => x.TotalAmount) })
            .ToListAsync(ct);
        var noteAdjustment = linkedNotes
            .GroupBy(x => x.InvoiceId)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.NoteType == "DebitNote" ? x.Total : -x.Total));

        return invoices.Select(x => new OpenInvoice(x.InvoiceId, x.Number, x.InvoiceDate, x.DueDate, x.BranchId,
            x.CustomerNameSnapshot, x.TotalAmount,
            Math.Max(0m, x.TotalAmount + noteAdjustment.GetValueOrDefault(x.InvoiceId) - allocations.GetValueOrDefault(x.InvoiceId) - writeOffs.GetValueOrDefault(x.InvoiceId))))
            .Where(x => x.Outstanding > 0).OrderBy(x => x.InvoiceDate).ToArray();
    }

    public async Task<object> ListReceiptsAsync(
        Guid? customerId, string? status, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M11Receipt>().AsNoTracking().AsQueryable();
        if (customerId is { } customer) query = query.Where(x => x.CustomerPartyId == customer);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        query = ApplyBranchScope(query, scopes);
        return await query.OrderByDescending(x => x.ReceiptDate)
            .Select(x => new
            {
                x.ReceiptId, x.CustomerPartyId, x.BranchId, x.Number, x.ReceiptDate, x.Status, x.PaymentMethod,
                x.ChequeStatus, x.ReferenceNumber, x.Amount, x.AllocatedAmount,
                x.AdvanceAmount, x.AdvanceRefundedAmount, x.CancellationReason, x.IsReconciled, x.BankDate, x.BankReference,
                x.WriteOffApprovalId, x.WriteOffInvoiceId, x.WriteOffVoucherId, x.WrittenOffAmount, x.Version
            }).ToListAsync(ct);
    }

    public async Task<object> ListNotesAsync(
        string? noteType, Guid? customerId, string? status,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M11Note>().AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(noteType)) query = query.Where(x => x.NoteType == noteType);
        if (customerId is { } cid) query = query.Where(x => x.CustomerPartyId == cid);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        return await ApplyBranchScope(query, scopes)
            .OrderByDescending(x => x.NoteDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct);
    }

    public Task<M11ReceiptRecord?> GetReceiptRecordAsync(
        Guid receiptId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
        => ReceiptRecordQuery(db, receiptId, scopes).SingleOrDefaultAsync(ct);

    public Task<M11NoteRecord?> GetNoteRecordAsync(
        Guid noteId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
        => NoteRecordQuery(db, noteId, scopes).SingleOrDefaultAsync(ct);

    internal static IQueryable<M11ReceiptRecord> ReceiptRecordQuery(
        BerynxDbContext db, Guid receiptId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
        => ApplyBranchScope(db.Set<M11Receipt>().AsNoTracking(), scopes)
            .Where(x => x.ReceiptId == receiptId)
            .Select(x => new M11ReceiptRecord(x.Number, x.ReceiptDate, x.Status, x.PaymentMethod, x.ChequeStatus,
                x.Amount, x.AllocatedAmount, x.AdvanceAmount, x.AdvanceRefundedAmount, x.CancellationReason));

    internal static IQueryable<M11NoteRecord> NoteRecordQuery(
        BerynxDbContext db, Guid noteId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
        => ApplyBranchScope(db.Set<M11Note>().AsNoTracking(), scopes)
            .Where(x => x.NoteId == noteId)
            .Select(x => new M11NoteRecord(x.NoteType, x.Number, x.NoteDate, x.Status, x.Reason, x.TaxableAmount,
                x.CgstAmount, x.SgstAmount, x.IgstAmount, x.RoundOffAmount, x.TotalAmount, x.CancellationReason));

    private static IQueryable<M11Note> ApplyBranchScope(
        IQueryable<M11Note> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    private static IQueryable<M10Invoice> ApplyBranchScope(
        IQueryable<M10Invoice> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    private static IQueryable<M11Receipt> ApplyBranchScope(
        IQueryable<M11Receipt> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    // â”€â”€ BR-M11-11: Bank reconciliation workspace â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€â”€
    public async Task<object> GetUnreconciledReceiptsAsync(
        Guid? branchId, DateOnly? from, DateOnly? to,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M11Receipt>().AsNoTracking()
            .Where(x => x.Status == "Posted" && !x.IsReconciled);
        if (branchId is { } b) query = query.Where(x => x.BranchId == b);
        if (from is { } f) query = query.Where(x => x.ReceiptDate >= f);
        if (to is { } t) query = query.Where(x => x.ReceiptDate <= t);
        query = ApplyBranchScope(query, scopes);
        var items = await query
            .OrderBy(x => x.ReceiptDate)
            .Select(x => new
            {
                x.ReceiptId, x.Number, x.ReceiptDate, x.PaymentMethod,
                x.ReferenceNumber, x.Amount, x.BranchId, x.CustomerPartyId, x.Version
            })
            .ToListAsync(ct);
        return new { items, totalCount = items.Count };
    }
}
