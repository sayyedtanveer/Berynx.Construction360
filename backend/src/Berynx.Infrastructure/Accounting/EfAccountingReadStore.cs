using System.Globalization;
using Berynx.Application.Accounting;
using Berynx.Domain.Accounting;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Accounting;

public sealed class EfAccountingReadStore(BerynxDbContext db) : IAccountingReadStore
{
    private static readonly HashSet<string> SystemLedgerCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "cash", "bank", "receivables", "payables", "opening-equity", "sales-revenue",
        "output-cgst", "output-sgst", "output-igst", "round-off", "tds-receivable",
        "tcs-payable", "bank-charges", "customer-advances"
    };

    public async Task<object> GetAccountsAsync(CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenant);
        return new
        {
            version = tenant.Version,
            items = (setup.Ledgers ?? []).Select(x => new
            {
                x.Code,
                x.Name,
                x.Group,
                isSystem = SystemLedgerCodes.Contains(x.Code),
                x.IsActive
            })
        };
    }

    public async Task<object> GetVouchersAsync(
        Guid? branchId, DateOnly? from, DateOnly? to, int page, int pageSize,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M12Voucher>().AsNoTracking().AsQueryable();
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        if (from is { } start) query = query.Where(x => x.VoucherDate >= start);
        if (to is { } end) query = query.Where(x => x.VoucherDate <= end);
        query = ApplyBranchScope(query, scopes);
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.VoucherDate).ThenByDescending(x => x.Number)
            .Skip((safePage - 1) * safeSize).Take(safeSize)
            .Select(x => new
            {
                x.VoucherId, x.Number, x.VoucherType, x.Status, x.VoucherDate,
                x.SourceModule, x.SourceEntityId, x.ReversalOfVoucherId,
                x.Narration, x.TotalDebit, x.TotalCredit
            }).ToListAsync(ct);
        return new { items, total, page = safePage, pageSize = safeSize };
    }

    public async Task<VoucherDetailReadModel?> GetVoucherDetailAsync(Guid voucherId, CancellationToken ct)
    {
        var voucher = await db.Set<M12Voucher>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.VoucherId == voucherId, ct);
        if (voucher is null) return null;

        var lines = await db.Set<M12VoucherLine>().AsNoTracking()
            .Where(x => x.VoucherId == voucherId)
            .OrderBy(x => x.VoucherLineId).ToListAsync(ct);
        var events = await db.Set<M12VoucherEvent>().AsNoTracking()
            .Where(x => x.VoucherId == voucherId)
            .OrderBy(x => x.OccurredAt)
            .Select(x => new { x.EventType, x.DetailJson, x.OccurredAt }).ToListAsync(ct);
        var reversal = await db.Set<M12Voucher>().AsNoTracking()
            .Where(x => x.ReversalOfVoucherId == voucherId)
            .Select(x => new { x.VoucherId, x.Number, x.VoucherDate })
            .SingleOrDefaultAsync(ct);

        return new VoucherDetailReadModel(voucher.BranchId, new { voucher, lines, events, reversedBy = reversal });
    }

    public async Task<object> GetTrialBalanceAsync(
        DateOnly? asOf, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var lines = from line in db.Set<M12VoucherLine>().AsNoTracking()
                    join voucher in db.Set<M12Voucher>().AsNoTracking()
                        on new { line.TenantId, line.VoucherId } equals new { voucher.TenantId, voucher.VoucherId }
                    where voucher.Status == "Posted" && (asOf == null || voucher.VoucherDate <= asOf)
                    select new { line, voucher };
        if (branchId is { } branch)
            lines = lines.Where(x => x.line.BranchId == branch || x.voucher.BranchId == branch);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            lines = lines.Where(x => branches.Contains(x.voucher.BranchId) ||
                                     x.line.BranchId != null && branches.Contains(x.line.BranchId.Value));
        }
        var balances = await lines.GroupBy(x => x.line.LedgerCode)
            .Select(g => new
            {
                ledgerCode = g.Key,
                debit = g.Sum(x => x.line.Debit),
                credit = g.Sum(x => x.line.Credit)
            }).OrderBy(x => x.ledgerCode).ToListAsync(ct);
        return new
        {
            asOf,
            balances,
            totalDebit = balances.Sum(x => x.debit),
            totalCredit = balances.Sum(x => x.credit)
        };
    }

    public async Task<object> GetLedgerBookAsync(
        string? ledgerCode, Guid? branchId, DateOnly? from, DateOnly? to,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = from line in db.Set<M12VoucherLine>().AsNoTracking()
                    join voucher in db.Set<M12Voucher>().AsNoTracking()
                        on new { line.TenantId, line.VoucherId } equals new { voucher.TenantId, voucher.VoucherId }
                    where voucher.Status == "Posted"
                    select new { line, voucher };
        if (!string.IsNullOrWhiteSpace(ledgerCode))
        {
            var code = ledgerCode.Trim().ToLowerInvariant();
            query = query.Where(x => x.line.LedgerCode.ToLower() == code);
        }
        if (branchId is { } branch)
            query = query.Where(x => x.line.BranchId == branch || x.voucher.BranchId == branch);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            query = query.Where(x => branches.Contains(x.voucher.BranchId) ||
                                     x.line.BranchId != null && branches.Contains(x.line.BranchId.Value));
        }

        var openingBalance = 0m;
        if (from is { } startDate)
        {
            openingBalance = await query.Where(x => x.voucher.VoucherDate < startDate)
                .SumAsync(x => x.line.Debit - x.line.Credit, ct);
            query = query.Where(x => x.voucher.VoucherDate >= startDate);
        }
        if (to is { } endDate)
            query = query.Where(x => x.voucher.VoucherDate <= endDate);

        var rows = await query.OrderBy(x => x.voucher.VoucherDate)
            .ThenBy(x => x.voucher.Number).ThenBy(x => x.line.VoucherLineId)
            .Select(x => new
            {
                x.voucher.VoucherId,
                x.voucher.Number,
                x.voucher.VoucherDate,
                x.voucher.VoucherType,
                x.voucher.SourceModule,
                x.line.LedgerCode,
                x.line.Narration,
                x.line.Debit,
                x.line.Credit
            }).Take(1000).ToListAsync(ct);

        var running = openingBalance;
        var entries = rows.Select(r =>
        {
            running += r.Debit - r.Credit;
            return new
            {
                r.VoucherId, r.Number, r.VoucherDate, r.VoucherType, r.SourceModule,
                r.LedgerCode, r.Narration, r.Debit, r.Credit, runningBalance = running
            };
        }).ToArray();

        return new
        {
            ledgerCode,
            from,
            to,
            openingBalance,
            closingBalance = running,
            entries
        };
    }

    public async Task<object> GetFinancialStatementsAsync(
        DateOnly? from, DateOnly? to, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var ledgersByCode = (setup.Ledgers ?? [])
            .ToDictionary(x => x.Code, x => x, StringComparer.OrdinalIgnoreCase);

        var baseQuery = from line in db.Set<M12VoucherLine>().AsNoTracking()
                        join voucher in db.Set<M12Voucher>().AsNoTracking()
                            on new { line.TenantId, line.VoucherId } equals new { voucher.TenantId, voucher.VoucherId }
                        where voucher.Status == "Posted"
                        select new { line, voucher };
        if (branchId is { } branch)
            baseQuery = baseQuery.Where(x => x.line.BranchId == branch || x.voucher.BranchId == branch);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            baseQuery = baseQuery.Where(x => branches.Contains(x.voucher.BranchId) ||
                                             x.line.BranchId != null && branches.Contains(x.line.BranchId.Value));
        }

        var plQuery = baseQuery;
        if (from is { } start) plQuery = plQuery.Where(x => x.voucher.VoucherDate >= start);
        if (to is { } end) plQuery = plQuery.Where(x => x.voucher.VoucherDate <= end);
        var plRaw = await plQuery.GroupBy(x => x.line.LedgerCode)
            .Select(g => new { ledgerCode = g.Key, debit = g.Sum(x => x.line.Debit), credit = g.Sum(x => x.line.Credit) })
            .ToListAsync(ct);

        var bsQuery = to is { } asOf ? baseQuery.Where(x => x.voucher.VoucherDate <= asOf) : baseQuery;
        var bsRaw = await bsQuery.GroupBy(x => x.line.LedgerCode)
            .Select(g => new { ledgerCode = g.Key, debit = g.Sum(x => x.line.Debit), credit = g.Sum(x => x.line.Credit) })
            .ToListAsync(ct);

        string GroupOf(string code) => ledgersByCode.TryGetValue(code, out var l) ? l.Group : "Unmapped";
        string NameOf(string code) => ledgersByCode.TryGetValue(code, out var l) ? l.Name : code;

        var income = plRaw.Where(x => GroupOf(x.ledgerCode) == "Income")
            .Select(x => new { x.ledgerCode, name = NameOf(x.ledgerCode), amount = x.credit - x.debit }).ToArray();
        var expenses = plRaw.Where(x => GroupOf(x.ledgerCode) == "Expenses")
            .Select(x => new { x.ledgerCode, name = NameOf(x.ledgerCode), amount = x.debit - x.credit }).ToArray();
        var totalIncome = income.Sum(x => x.amount);
        var totalExpenses = expenses.Sum(x => x.amount);
        var netProfit = totalIncome - totalExpenses;

        var assets = bsRaw.Where(x => GroupOf(x.ledgerCode) == "Assets")
            .Select(x => new { x.ledgerCode, name = NameOf(x.ledgerCode), amount = x.debit - x.credit }).ToArray();
        var liabilities = bsRaw.Where(x => GroupOf(x.ledgerCode) == "Liabilities")
            .Select(x => new { x.ledgerCode, name = NameOf(x.ledgerCode), amount = x.credit - x.debit }).ToArray();
        var equity = bsRaw.Where(x => GroupOf(x.ledgerCode) == "Equity")
            .Select(x => new { x.ledgerCode, name = NameOf(x.ledgerCode), amount = x.credit - x.debit }).ToArray();
        var totalAssets = assets.Sum(x => x.amount);
        var totalLiabilities = liabilities.Sum(x => x.amount);
        var totalEquity = equity.Sum(x => x.amount);
        var bsNetProfit = bsRaw.Where(x => GroupOf(x.ledgerCode) == "Income").Sum(x => x.credit - x.debit)
                        - bsRaw.Where(x => GroupOf(x.ledgerCode) == "Expenses").Sum(x => x.debit - x.credit);

        return new
        {
            from,
            to,
            profitAndLoss = new { income, expenses, totalIncome, totalExpenses, netProfit },
            balanceSheet = new
            {
                assets,
                liabilities,
                equity,
                currentPeriodProfit = bsNetProfit,
                totalAssets,
                totalLiabilitiesAndEquity = totalLiabilities + totalEquity + bsNetProfit
            }
        };
    }

    public async Task<object> GetPeriodsAsync(CancellationToken ct)
    {
        return await db.Set<M12FinancialPeriod>().AsNoTracking()
            .OrderBy(x => x.PeriodStart)
            .Select(x => new { x.PeriodStart, x.PeriodEnd, x.IsLocked, x.LockReason, x.LockedAt })
            .ToListAsync(ct);
    }

    public async Task<object> GetLedgerMappingsAsync(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var query = db.Set<M12LedgerMapping>().AsNoTracking();
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            query = query.Where(x => branches.Contains(x.BranchId));
        }

        return new
        {
            items = await query.OrderBy(x => x.BranchId).ThenBy(x => x.MappingCode)
                .ThenByDescending(x => x.EffectiveFrom).ToListAsync(ct),
            codes = M12MappingCodes.All,
            branches = setup.Branches.Where(x => scopes.Any(scope => scope.ScopeType == "All" || scope.ScopeType == "Branch" && scope.ScopeId == x.Id))
                .Select(x => new { x.Id, x.Name, x.Gstin }),
            accounts = (setup.Ledgers ?? []).Where(x => x.IsActive).Select(x => new { x.Code, x.Name, x.Group, isActive = x.IsActive })
        };
    }

    private static IQueryable<M12Voucher> ApplyBranchScope(
        IQueryable<M12Voucher> query, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes)
    {
        if (scopes.Any(x => x.ScopeType == "All")) return query;
        var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        return query.Where(x => branches.Contains(x.BranchId));
    }

    // ── BR-M12-10: Tally XML Export ──────────────────────────────────────────
    public async Task<string> GetTallyXmlExportAsync(
        Guid tenantId, DateOnly from, DateOnly to,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M12Voucher>().AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == "Posted" && x.VoucherDate >= from && x.VoucherDate <= to);
        query = ApplyBranchScope(query, scopes);

        var vouchers = await query
            .OrderBy(x => x.VoucherDate)
            .ThenBy(x => x.Number)
            .ThenBy(x => x.VoucherId)
            .ToListAsync(ct);

        var voucherIds = vouchers.Select(v => v.VoucherId).ToArray();
        var lines = await db.Set<M12VoucherLine>().AsNoTracking()
            .Where(l => l.TenantId == tenantId && voucherIds.Contains(l.VoucherId))
            .OrderBy(l => l.VoucherLineId)
            .ToListAsync(ct);

        var linesByVoucher = lines.GroupBy(l => l.VoucherId).ToDictionary(g => g.Key, g => g.ToList());

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
        sb.AppendLine("<ENVELOPE>");
        sb.AppendLine("  <HEADER>");
        sb.AppendLine("    <TALLYREQUEST>Import Data</TALLYREQUEST>");
        sb.AppendLine("  </HEADER>");
        sb.AppendLine("  <BODY>");
        sb.AppendLine("    <IMPORTDATA>");
        sb.AppendLine("      <REQUESTDESC>");
        sb.AppendLine("        <REPORTNAME>Vouchers</REPORTNAME>");
        sb.AppendLine("      </REQUESTDESC>");
        sb.AppendLine("      <REQUESTDATA>");

        foreach (var v in vouchers)
        {
            var vchType = v.VoucherType switch
            {
                "Receipt" => "Receipt",
                "Payment" => "Payment",
                "Sales" => "Sales",
                "Purchase" => "Purchase",
                _ => "Journal"
            };

            var dateStr = v.VoucherDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            sb.AppendLine("        <TALLYMESSAGE xmlns:UDF=\"TallyUDF\">");
            sb.AppendLine($"          <VOUCHER VCHTYPE=\"{vchType}\" ACTION=\"Create\">");
            sb.AppendLine($"            <DATE>{dateStr}</DATE>");
            sb.AppendLine($"            <VOUCHERNUMBER>{System.Security.SecurityElement.Escape(v.Number)}</VOUCHERNUMBER>");
            sb.AppendLine($"            <NARRATION>{System.Security.SecurityElement.Escape(v.Narration)}</NARRATION>");

            if (linesByVoucher.TryGetValue(v.VoucherId, out var vLines))
            {
                foreach (var line in vLines)
                {
                    sb.AppendLine("            <ALLLEDGERENTRIES.LIST>");
                    sb.AppendLine($"              <LEDGERNAME>{System.Security.SecurityElement.Escape(line.LedgerCode)}</LEDGERNAME>");
                    sb.AppendLine($"              <ISDEEMEDPOSITIVE>{(line.Debit > 0 ? "Yes" : "No")}</ISDEEMEDPOSITIVE>");
                    var amount = line.Debit > 0 ? -line.Debit : line.Credit;
                    sb.AppendLine($"              <AMOUNT>{amount.ToString("F2", CultureInfo.InvariantCulture)}</AMOUNT>");
                    sb.AppendLine("            </ALLLEDGERENTRIES.LIST>");
                }
            }

            sb.AppendLine("          </VOUCHER>");
            sb.AppendLine("        </TALLYMESSAGE>");
        }

        sb.AppendLine("      </REQUESTDATA>");
        sb.AppendLine("    </IMPORTDATA>");
        sb.AppendLine("  </BODY>");
        sb.AppendLine("</ENVELOPE>");

        return sb.ToString();
    }
}
