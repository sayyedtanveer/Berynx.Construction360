using System.Data;
using Berynx.Application.Reports;
using Berynx.Domain.Accounting;
using Berynx.Domain.Invoicing;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Receivables;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Receivables;

public sealed partial class EfReceivablesReadStore
{
    public async Task<object> GetStatementOptionsAsync(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branches = setup.Branches.Where(branch =>
            scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == branch.Id))
            .Select(branch => new { branch.Id, branch.Name }).ToArray();
        var invoices = ApplyBranchScope(db.Set<M10Invoice>().AsNoTracking(), scopes).Where(x => x.VoucherId != null);
        var receipts = ApplyBranchScope(db.Set<M11Receipt>().AsNoTracking(), scopes).Where(x => x.VoucherId != null);
        var notes = ApplyBranchScope(db.Set<M11Note>().AsNoTracking(), scopes).Where(x => x.VoucherId != null);
        var customers = await db.Set<M03Party>().AsNoTracking().Where(party =>
                invoices.Any(x => x.TenantId == party.TenantId && x.CustomerPartyId == party.PartyId) ||
                receipts.Any(x => x.TenantId == party.TenantId && x.CustomerPartyId == party.PartyId) ||
                notes.Any(x => x.TenantId == party.TenantId && x.CustomerPartyId == party.PartyId))
            .OrderBy(x => x.TradeName ?? x.LegalName).ThenBy(x => x.PartyId)
            .Select(x => new { x.PartyId, Name = x.TradeName ?? x.LegalName }).ToArrayAsync(ct);
        return new { branches, customers };
    }

    public async Task<object?> GetCustomerStatementAsync(Guid customerId, Guid? branchId, DateOnly? from, DateOnly? to,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue).Select(x => x.ScopeId!.Value).ToArray();
        if (!scopes.Any(x => x.ScopeType == "All") &&
            (branches.Length == 0 || branchId.HasValue && !branches.Contains(branchId.Value)))
            return null;

        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var customerName = await db.Set<M03Party>().AsNoTracking()
            .Where(party => party.PartyId == customerId && db.Set<M03PartyRole>().Any(role =>
                role.TenantId == party.TenantId && role.PartyId == party.PartyId && role.RoleCode == "Customer"))
            .Select(party => party.TradeName ?? party.LegalName).SingleOrDefaultAsync(ct);
        if (customerName is null) return null;

        var query = StatementMovements(db, customerId, branchId, scopes);
        var openingBalance = 0m;
        if (from is { } start)
        {
            openingBalance = await query.Where(x => x.Date < start).SumAsync(x => x.Debit - x.Credit, ct);
            query = query.Where(x => x.Date >= start);
        }
        if (to is { } end) query = query.Where(x => x.Date <= end);
        var movements = await query.OrderBy(x => x.Date).ThenBy(x => x.VoucherNumber).ThenBy(x => x.VoucherId)
            .ToArrayAsync(ct);

        var entries = movements.Select(x => new
        {
            id = x.IsReversal || x.VoucherType is "Journal" or "Payment" ? x.VoucherId : x.SourceId,
            x.VoucherId,
            date = x.Date,
            number = x.DisplayNumber,
            kind = MovementLabel(x.VoucherType, x.IsReversal),
            x.Debit,
            x.Credit
        }).ToArray();
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        var outstanding = await ReadOpenInvoices(db, customerId, branchId, scopes, ct);
        var ageing = outstanding.Where(x => x.InvoiceDate <= today)
            .GroupBy(x => ReceivableAgeing.Bucket(today, x.DueDate))
            .Select(x => new { bucket = x.Key, outstanding = x.Sum(row => row.Outstanding) })
            .ToArray();
        await snapshot.CommitAsync(ct);

        var totalDebit = entries.Sum(x => x.Debit);
        var totalCredit = entries.Sum(x => x.Credit);
        return new
        {
            customerId, customerName, from, to, openingBalance, totalDebit, totalCredit,
            closingBalance = openingBalance + totalDebit - totalCredit,
            ageingAsOf = today,
            ageing,
            entries
        };
    }

    internal static IQueryable<CustomerMovement> StatementMovements(BerynxDbContext db, Guid customerId, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        var vouchers = db.Set<M12Voucher>().AsNoTracking().Where(x => x.Status == "Posted");
        var scopedVouchers = vouchers;
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId.HasValue)
                .Select(x => x.ScopeId!.Value).ToArray();
            scopedVouchers = scopedVouchers.Where(x => branches.Contains(x.BranchId));
        }
        if (branchId is { } branch) scopedVouchers = scopedVouchers.Where(x => x.BranchId == branch);

        var invoiceRows = db.Set<M10Invoice>().AsNoTracking().Where(x => x.CustomerPartyId == customerId && x.VoucherId != null);
        var receiptRows = db.Set<M11Receipt>().AsNoTracking().Where(x => x.CustomerPartyId == customerId && x.VoucherId != null);
        var noteRows = db.Set<M11Note>().AsNoTracking().Where(x => x.CustomerPartyId == customerId && x.VoucherId != null);
        var invoices = invoiceRows.Select(x => new { x.TenantId, x.BranchId, Id = x.InvoiceId, x.VoucherId,
            x.Number, SourceModule = "M10", VoucherType = "Sales" });
        var receipts = receiptRows.Select(x => new { x.TenantId, x.BranchId, Id = x.ReceiptId, x.VoucherId,
            x.Number, SourceModule = "M11", VoucherType = "Receipt" });
        var notes = noteRows.Select(x => new { x.TenantId, x.BranchId, Id = x.NoteId, x.VoucherId,
            x.Number, SourceModule = "M11", VoucherType = x.NoteType });
        var writeOffs = receiptRows.Where(x => x.WriteOffVoucherId != null)
            .Select(x => new { x.TenantId, x.BranchId, Id = x.ReceiptId, VoucherId = x.WriteOffVoucherId,
                x.Number, SourceModule = "M11", VoucherType = "Journal" });

        var refunds = from voucher in vouchers
                      join receipt in receiptRows on new { voucher.TenantId, voucher.BranchId, SourceId = voucher.SourceEntityId }
                          equals new { receipt.TenantId, receipt.BranchId, SourceId = (Guid?)receipt.ReceiptId }
                      where voucher.SourceModule == "M11" && voucher.VoucherType == "Payment" && voucher.ReversalOfVoucherId == null
                      select new { voucher.TenantId, voucher.BranchId, Id = receipt.ReceiptId, VoucherId = (Guid?)voucher.VoucherId,
                          voucher.Number, SourceModule = "M11", VoucherType = "Payment" };

        var sources = invoices.Concat(receipts).Concat(notes).Concat(writeOffs).Concat(refunds);
        return from voucher in scopedVouchers
               join source in sources
                   on new { voucher.TenantId, voucher.BranchId, SourceId = voucher.SourceEntityId,
                       OriginalId = (Guid?)(voucher.ReversalOfVoucherId ?? voucher.VoucherId), voucher.SourceModule, voucher.VoucherType }
                   equals new { source.TenantId, source.BranchId, SourceId = (Guid?)source.Id,
                       OriginalId = source.VoucherId, source.SourceModule, source.VoucherType }
               join original in vouchers on new { source.TenantId, source.VoucherId }
                   equals new { original.TenantId, VoucherId = (Guid?)original.VoucherId }
               join line in db.Set<M12VoucherLine>().AsNoTracking()
                   on new { voucher.TenantId, voucher.VoucherId, BranchId = (Guid?)voucher.BranchId }
                   equals new { line.TenantId, line.VoucherId, line.BranchId }
               where original.ReversalOfVoucherId == null && original.SourceModule == voucher.SourceModule &&
                     original.SourceEntityId == voucher.SourceEntityId && original.BranchId == voucher.BranchId &&
                     original.VoucherType == voucher.VoucherType && line.PartyId == customerId
               group line by new
               {
                   voucher.VoucherId, voucher.VoucherType, voucher.VoucherDate, voucher.Number, voucher.ReversalOfVoucherId,
                   SourceId = source.Id, SourceNumber = source.Number
               } into movement
               select new CustomerMovement
               {
                   VoucherId = movement.Key.VoucherId,
                   SourceId = movement.Key.SourceId,
                   Date = movement.Key.VoucherDate,
                   VoucherNumber = movement.Key.Number,
                   DisplayNumber = movement.Key.ReversalOfVoucherId != null ||
                       movement.Key.VoucherType == "Journal" || movement.Key.VoucherType == "Payment"
                       ? movement.Key.Number : movement.Key.SourceNumber,
                   VoucherType = movement.Key.VoucherType,
                   IsReversal = movement.Key.ReversalOfVoucherId != null,
                   Debit = movement.Sum(x => x.Debit),
                   Credit = movement.Sum(x => x.Credit),
               };
    }

    private static string MovementLabel(string type, bool reversal)
    {
        var label = type switch
        {
            "Sales" => "Invoice",
            "CreditNote" => "Credit note",
            "DebitNote" => "Debit note",
            "Payment" => "Advance refund",
            "Journal" => "Write-off",
            _ => "Receipt"
        };
        return reversal ? $"{label} reversal" : label;
    }

    internal sealed class CustomerMovement
    {
        public Guid VoucherId { get; init; }
        public Guid SourceId { get; init; }
        public DateOnly Date { get; init; }
        public required string VoucherNumber { get; init; }
        public required string DisplayNumber { get; init; }
        public required string VoucherType { get; init; }
        public bool IsReversal { get; init; }
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
    }
}
