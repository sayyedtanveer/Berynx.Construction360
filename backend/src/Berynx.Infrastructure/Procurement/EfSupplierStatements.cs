using System.Data;
using Berynx.Application.Procurement;
using Berynx.Domain.Accounting;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Procurement;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Procurement;

public sealed partial class EfProcurementReadStore
{
    public async Task<SupplierStatementOptions> GetStatementOptionsAsync(Guid? branchId,
        IReadOnlyList<IReadOnlyList<(string ScopeType, Guid? ScopeId)>> grants, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branches = setup.Branches
            .Where(x => grants.All(scopes => SupplierStatementHandler.CoversBranch(scopes, x.Id)))
            .OrderBy(x => x.Name).Select(x => new SupplierStatementOption(x.Id, x.Name)).ToArray();
        if (branchId is not { } selected || !branches.Any(x => x.Id == selected))
            return new SupplierStatementOptions(branches, []);

        var lines = SupplierStatementLines(db, selected, null);
        var suppliers = await db.Set<M03Party>().AsNoTracking()
            .Where(party => lines.Any(x => x.TenantId == party.TenantId && x.PartyId == party.PartyId))
            .OrderBy(x => x.TradeName ?? x.LegalName).ThenBy(x => x.PartyId)
            .Select(x => new SupplierStatementOption(x.PartyId, x.TradeName ?? x.LegalName)).ToArrayAsync(ct);
        return new SupplierStatementOptions(branches, suppliers);
    }

    public async Task<SupplierStatement?> GetSupplierStatementAsync(Guid branchId, Guid supplierId,
        DateOnly from, DateOnly to, DateOnly today, int page, bool export, CancellationToken ct)
    {
        // The totals, page and current allocation amounts must share the same snapshot.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branch = setup.Branches.SingleOrDefault(x => x.Id == branchId);
        if (branch is null) return null;
        var lines = SupplierStatementLines(db, branchId, supplierId);
        var supplier = await db.Set<M03Party>().AsNoTracking().Where(party => party.PartyId == supplierId &&
            lines.Any(x => x.TenantId == party.TenantId && x.PartyId == party.PartyId))
            .Select(x => x.TradeName ?? x.LegalName).SingleOrDefaultAsync(ct);
        if (supplier is null) return null;

        var opening = await lines.Where(x => x.Date < from).SumAsync(x => x.Credit - x.Debit, ct);
        var period = lines.Where(x => x.Date >= from && x.Date <= to);
        var movements = await period.GroupBy(x => 1)
            .Select(group => new { Count = group.Count(), Debit = group.Sum(x => x.Debit), Credit = group.Sum(x => x.Credit) })
            .SingleOrDefaultAsync(ct);
        var total = movements?.Count ?? 0;
        var pageSize = export ? SupplierStatement.ExportLimit : 25;
        page = export ? 1 : Math.Clamp(page, 1, total == 0 ? 1 : (total - 1) / pageSize + 1);
        SupplierStatementEntry[] entries = [];
        if (!export || total <= SupplierStatement.ExportLimit)
        {
            entries = await period.OrderBy(x => x.Date).ThenBy(x => x.Number).ThenBy(x => x.LineId)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .Select(x => new SupplierStatementEntry(x.LineId, x.VoucherId, x.Date, x.Number,
                    x.Reversal ? x.VoucherType == "Purchase" ? "Bill reversal" : "Payment reversal"
                        : x.VoucherType == "Purchase" ? "Bill" : "Payment",
                    x.Reference, x.Debit, x.Credit)).ToArrayAsync(ct);
        }

        // The handler already verified all full-branch grants. Reuse the approved open-bill predicate.
        (string ScopeType, Guid? ScopeId)[] scope = [("Branch", branchId)];
        var bills = OpenPayables(db, Guid.Empty, today, scope, scope, useReversalDate: true)
            .Where(x => x.BranchId == branchId && x.SupplierPartyId == supplierId);
        var day30 = today.AddDays(-30);
        var day60 = today.AddDays(-60);
        var day90 = today.AddDays(-90);
        var buckets = await bills.GroupBy(x => 1).Select(group => new
        {
            Current = group.Sum(x => x.DueDate >= today ? x.Outstanding : 0m),
            PastDue30 = group.Sum(x => x.DueDate < today && x.DueDate >= day30 ? x.Outstanding : 0m),
            PastDue60 = group.Sum(x => x.DueDate < day30 && x.DueDate >= day60 ? x.Outstanding : 0m),
            PastDue90 = group.Sum(x => x.DueDate < day60 && x.DueDate >= day90 ? x.Outstanding : 0m),
            PastDueOver90 = group.Sum(x => x.DueDate < day90 ? x.Outstanding : 0m)
        }).SingleOrDefaultAsync(ct);
        var ageing = new SupplierStatementAgeing(today, buckets?.Current ?? 0m, buckets?.PastDue30 ?? 0m,
            buckets?.PastDue60 ?? 0m, buckets?.PastDue90 ?? 0m, buckets?.PastDueOver90 ?? 0m);
        await snapshot.CommitAsync(ct);
        return new SupplierStatement(branch.Name, supplier, from, to, opening,
            movements?.Debit ?? 0m, movements?.Credit ?? 0m, ageing, total, page, pageSize, entries);
    }

    internal static IQueryable<SupplierStatementLine> SupplierStatementLines(BerynxDbContext db, Guid branchId, Guid? supplierId)
    {
        var vouchers = db.Set<M12Voucher>().AsNoTracking();
        var lines = db.Set<M12VoucherLine>().AsNoTracking();
        var invoices = db.Set<M07SupplierInvoice>().AsNoTracking();
        var orders = db.Set<M07PurchaseOrder>().AsNoTracking();
        var payments = db.Set<M07SupplierPayment>().AsNoTracking();
        return from voucher in vouchers
               join original in vouchers
                   on new { voucher.TenantId, Id = voucher.ReversalOfVoucherId ?? voucher.VoucherId }
                   equals new { original.TenantId, Id = original.VoucherId }
               join line in lines
                   on new { voucher.TenantId, voucher.VoucherId } equals new { line.TenantId, line.VoucherId }
               where voucher.BranchId == branchId && line.BranchId == branchId && line.PartyId != null &&
                     (!supplierId.HasValue || line.PartyId == supplierId) &&
                     voucher.Status == "Posted" && voucher.SourceModule == "M07" &&
                     original.BranchId == branchId && original.Status == "Posted" && original.SourceModule == "M07" &&
                     original.ReversalOfVoucherId == null && original.SourceEntityId == voucher.SourceEntityId &&
                     original.VoucherType == voucher.VoucherType &&
                     (original.VoucherType == "Purchase" && invoices.Any(x => x.TenantId == voucher.TenantId &&
                         x.SupplierInvoiceId == original.SourceEntityId && x.JournalId == original.VoucherId &&
                         x.PostedAt != null && x.SupplierPartyId == line.PartyId &&
                         orders.Any(order => order.TenantId == x.TenantId && order.PurchaseOrderId == x.PurchaseOrderId &&
                             order.SupplierPartyId == x.SupplierPartyId && order.BranchId == branchId)) ||
                      original.VoucherType == "Payment" && payments.Any(x => x.TenantId == voucher.TenantId &&
                          x.SupplierPaymentId == original.SourceEntityId && x.JournalId == original.VoucherId &&
                          x.PostedAt != null && x.SupplierPartyId == line.PartyId && x.BranchId == branchId &&
                          (voucher.ReversalOfVoucherId == null || x.ReversalJournalId == voucher.VoucherId)))
               select new SupplierStatementLine
               {
                   TenantId = line.TenantId, PartyId = line.PartyId!.Value, LineId = line.VoucherLineId,
                   VoucherId = voucher.VoucherId, Date = voucher.VoucherDate, Number = voucher.Number,
                   VoucherType = voucher.VoucherType, Reversal = voucher.ReversalOfVoucherId != null,
                   Reference = voucher.Narration, Debit = line.Debit, Credit = line.Credit
               };
    }

    internal sealed class SupplierStatementLine
    {
        public Guid TenantId { get; init; }
        public Guid PartyId { get; init; }
        public Guid LineId { get; init; }
        public Guid VoucherId { get; init; }
        public DateOnly Date { get; init; }
        public required string Number { get; init; }
        public required string VoucherType { get; init; }
        public bool Reversal { get; init; }
        public required string Reference { get; init; }
        public decimal Debit { get; init; }
        public decimal Credit { get; init; }
    }
}
