using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Accounting;
using Berynx.Application.Common;
using Berynx.Domain.Accounting;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Accounting;

public sealed class EfAccountingWriteStore(
    BerynxDbContext db,
    IM12PostingEngine postingEngine) : IAccountingWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> SystemLedgerCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        "cash", "bank", "receivables", "payables", "opening-equity", "sales-revenue",
        "output-cgst", "output-sgst", "output-igst", "round-off", "tds-receivable",
        "tcs-payable", "bank-charges", "customer-advances"
    };

    public async Task<ApplicationResult> CreateAccountAsync(
        Guid actorUserId, M12AccountWrite request, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().SingleAsync(ct);
        if (tenant.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });

        var beforeJson = tenant.Configuration;
        var setup = TenantSetupJson.Decode(tenant);
        if ((setup.Ledgers ?? []).Any(x => x.Code.Equals(request.Code, StringComparison.OrdinalIgnoreCase)))
            return ApplicationResult.Conflict(new { detail = "Ledger code already exists in this tenant." });
        if ((setup.Ledgers ?? []).Any(x => x.Name.Equals(request.Name, StringComparison.OrdinalIgnoreCase)))
            return ApplicationResult.Conflict(new { detail = "Account name already exists in this tenant." });

        setup.Ledgers = (setup.Ledgers ?? []).Append(new LedgerDefinition(request.Code, request.Name, request.Group)).ToArray();
        tenant.Configuration = TenantSetupJson.Encode(setup);
        tenant.Version++;
        db.Add(new SetupEvent
        {
            TenantId = tenant.TenantId,
            Id = Guid.NewGuid(),
            Actor = actorUserId.ToString(),
            Action = "M12 ledger account created",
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
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });
        }

        return ApplicationResult.Created($"/api/v1/m12/accounts/{request.Code}", new
        {
            code = request.Code,
            name = request.Name,
            group = request.Group,
            isActive = true
        });
    }

    public async Task<ApplicationResult> RenameAccountAsync(
        Guid actorUserId, string code, M12AccountRename request, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().SingleAsync(ct);
        var beforeJson = tenant.Configuration;
        var setup = TenantSetupJson.Decode(tenant);

        var existing = (setup.Ledgers ?? []).SingleOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (existing is null) return ApplicationResult.NotFound();
        if (SystemLedgerCodes.Contains(existing.Code))
            return ApplicationResult.Conflict(new { detail = "System chart accounts cannot be renamed." });
        if ((setup.Ledgers ?? []).Any(x => !x.Code.Equals(code, StringComparison.OrdinalIgnoreCase) && x.Name.Equals(request.Name, StringComparison.OrdinalIgnoreCase)))
            return ApplicationResult.Conflict(new { detail = "Account name already exists in this tenant." });
        if (tenant.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });

        setup.Ledgers = (setup.Ledgers ?? []).Select(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
            ? x with { Name = request.Name } : x).ToArray();
        tenant.Configuration = TenantSetupJson.Encode(setup);
        tenant.Version++;
        db.Add(new SetupEvent
        {
            TenantId = tenant.TenantId,
            Id = Guid.NewGuid(),
            Actor = actorUserId.ToString(),
            Action = "M12 ledger account renamed",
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
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });
        }

        return ApplicationResult.Ok(new { code, name = request.Name });
    }

    public async Task<ApplicationResult> DeactivateAccountAsync(
        Guid actorUserId, string code, M12AccountDeactivate request, CancellationToken ct)
    {
        if (SystemLedgerCodes.Contains(code))
            return ApplicationResult.Conflict(new { detail = "System chart accounts cannot be deactivated." });
        if (await db.Set<M12VoucherLine>().AnyAsync(x => x.LedgerCode.ToLower() == code.ToLower(), ct))
            return ApplicationResult.Conflict(new { detail = "A ledger used by a posted voucher cannot be deactivated; use an authorized reversal/correction instead." });
        if (await db.Set<M12LedgerMapping>().AnyAsync(x => x.LedgerCode.ToLower() == code.ToLower() && x.IsActive, ct))
            return ApplicationResult.Conflict(new { detail = "Deactivate all active accounting mappings before deactivating this ledger." });

        var tenant = await db.Set<Tenant>().SingleAsync(ct);
        if (tenant.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });

        var beforeJson = tenant.Configuration;
        var setup = TenantSetupJson.Decode(tenant);
        var ledger = (setup.Ledgers ?? []).SingleOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase))
            ?? throw new ValidationException("Ledger account not found.");
        if (!ledger.IsActive)
            throw new ValidationException("Ledger account is already inactive.");

        setup.Ledgers = (setup.Ledgers ?? []).Select(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase)
            ? x with { IsActive = false } : x).ToArray();
        tenant.Configuration = TenantSetupJson.Encode(setup);
        tenant.Version++;
        db.Add(new SetupEvent
        {
            TenantId = tenant.TenantId,
            Id = Guid.NewGuid(),
            Actor = actorUserId.ToString(),
            Action = "M12 ledger account deactivated",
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
            return ApplicationResult.Conflict(new { detail = "Tenant chart changed concurrently; reload before retrying." });
        }

        return ApplicationResult.Ok(new { code, isActive = false, version = tenant.Version });
    }

    public async Task<ApplicationResult> ReverseManualVoucherAsync(
        Guid actorUserId, Guid tenantId, Guid voucherId, M12ReverseVoucherRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var voucher = await db.Set<M12Voucher>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.VoucherId == voucherId, ct);
        if (voucher is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == voucher.BranchId))
            return ApplicationResult.Forbid();
        if (voucher.SourceModule != "Manual")
            return ApplicationResult.Conflict(new { detail = $"Vouchers from {voucher.SourceModule} must be reversed from their source module." });
        if (voucher.Status != "Posted" || voucher.ReversalOfVoucherId is not null)
            return ApplicationResult.Conflict(new { detail = "Only an unreversed posted manual voucher can be reversed." });

        var originalLines = await db.Set<M12VoucherLine>().AsNoTracking()
            .Where(x => x.VoucherId == voucherId)
            .OrderBy(x => x.VoucherLineId).ToListAsync(ct);
        try
        {
            var reversalLines = M12Rules.ReversalLines(originalLines);
            var reversalDate = request.ReversalDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var posted = await postingEngine.PostAsync(new M12PostCommand(
                tenantId, actorUserId, voucher.BranchId, reversalDate,
                voucher.VoucherType, "Manual", voucher.VoucherId,
                $"M12:{voucher.VoucherId}:reverse",
                $"Reversal of {voucher.Number}: {request.Reason.Trim()}",
                reversalLines, IsManual: false, ReversalOfVoucherId: voucher.VoucherId), ct);
            return ApplicationResult.Created($"/api/v1/m12/vouchers/{posted.VoucherId}", posted);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
    }

    public async Task<ApplicationResult> LockPeriodAsync(
        Guid actorUserId, Guid tenantId, M12FinancialPeriod request, CancellationToken ct)
    {
        var period = await db.Set<M12FinancialPeriod>()
            .SingleOrDefaultAsync(x => x.PeriodStart == request.PeriodStart, ct);
        if (period?.IsLocked == true)
            return ApplicationResult.Conflict(new { detail = "This accounting period is already locked." });
        if (period is null)
        {
            period = new M12FinancialPeriod
            {
                TenantId = tenantId,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd
            };
            db.Add(period);
        }
        period.IsLocked = true;
        period.LockReason = request.LockReason!.Trim();
        period.LockedByUserId = actorUserId;
        period.LockedAt = DateTimeOffset.UtcNow;
        db.Add(new M12PeriodEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            PeriodStart = request.PeriodStart,
            ActorUserId = actorUserId,
            EventType = "Period locked",
            Reason = request.LockReason.Trim(),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { period.PeriodStart, period.PeriodEnd, period.IsLocked, period.LockReason });
    }

    public async Task<ApplicationResult> UnlockPeriodAsync(
        Guid actorUserId, Guid tenantId, M12UnlockPeriodRequest request, CancellationToken ct)
    {
        var period = await db.Set<M12FinancialPeriod>()
            .SingleOrDefaultAsync(x => x.PeriodStart == request.PeriodStart, ct);
        if (period is null || !period.IsLocked)
            return ApplicationResult.Conflict(new { detail = "This accounting period is not currently locked." });
        period.IsLocked = false;
        period.LockReason = request.Reason.Trim();
        period.LockedByUserId = actorUserId;
        period.LockedAt = DateTimeOffset.UtcNow;
        db.Add(new M12PeriodEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            PeriodStart = request.PeriodStart,
            ActorUserId = actorUserId,
            EventType = "Period unlocked",
            Reason = request.Reason.Trim(),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { period.PeriodStart, period.PeriodEnd, period.IsLocked, period.LockReason });
    }

    public async Task<ApplicationResult> CreateLedgerMappingAsync(
        Guid actorUserId, Guid tenantId, M12LedgerMappingCreateRequest request, CancellationToken ct)
    {
        var setup = TenantSetupJson.Decode(await db.Set<Tenant>().AsNoTracking().SingleAsync(ct));
        var branch = setup.Branches.SingleOrDefault(x => x.Id == request.BranchId);
        if (branch is null || string.IsNullOrWhiteSpace(branch.Gstin))
            return ApplicationResult.Conflict(new { detail = "Select a configured branch with a GSTIN." });
        var ledger = (setup.Ledgers ?? []).SingleOrDefault(x => x.IsActive &&
            x.Code.Equals(request.LedgerCode, StringComparison.OrdinalIgnoreCase));
        if (ledger is null)
            return ApplicationResult.Conflict(new { detail = "The ledger must be an active account in this tenant's chart of accounts." });
        try { M12LedgerMappingRules.RequireLedgerGroup(request.MappingCode, ledger.Group); }
        catch (InvalidOperationException ex) { return ApplicationResult.Conflict(new { detail = ex.Message }); }

        await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var overlaps = await db.Set<M12LedgerMapping>()
            .Where(x => x.BranchId == request.BranchId && x.Gstin == branch.Gstin &&
                        x.MappingCode == request.MappingCode && x.IsActive &&
                        (x.EffectiveTo == null || x.EffectiveTo >= request.EffectiveFrom) &&
                        (request.EffectiveTo == null || x.EffectiveFrom <= request.EffectiveTo))
            .ToListAsync(ct);
        if (overlaps.Any(x => x.EffectiveFrom >= request.EffectiveFrom))
            return ApplicationResult.Conflict(new { detail = "The effective range overlaps a later mapping. End or deactivate that mapping first." });

        var now = DateTimeOffset.UtcNow;
        foreach (var prior in overlaps)
        {
            prior.EffectiveTo = request.EffectiveFrom.AddDays(-1);
            prior.Version++;
            db.Add(new M12LedgerMappingEvent
            {
                TenantId = tenantId,
                EventId = Guid.NewGuid(),
                MappingId = prior.MappingId,
                ActorUserId = actorUserId,
                EventType = "Superseded by effective-dated mapping",
                DetailJson = JsonSerializer.Serialize(new { prior.EffectiveTo, newCode = request.MappingCode }, Json),
                OccurredAt = now
            });
        }
        var mapping = new M12LedgerMapping
        {
            TenantId = tenantId,
            MappingId = Guid.NewGuid(),
            MappingCode = request.MappingCode,
            BranchId = branch.Id,
            Gstin = branch.Gstin,
            LedgerCode = request.LedgerCode,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            IsActive = true,
            CreatedByUserId = actorUserId,
            CreatedAt = now
        };
        db.Add(mapping);
        db.Add(new M12LedgerMappingEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            MappingId = mapping.MappingId,
            ActorUserId = actorUserId,
            EventType = "Ledger mapping created",
            DetailJson = JsonSerializer.Serialize(new
            {
                mapping.MappingCode, mapping.BranchId, mapping.Gstin, mapping.LedgerCode,
                mapping.EffectiveFrom, mapping.EffectiveTo
            }, Json),
            OccurredAt = now
        });
        try
        {
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (DbUpdateException)
        {
            return ApplicationResult.Conflict(new { detail = "A mapping changed concurrently; reload and retry." });
        }
        return ApplicationResult.Created($"/api/v1/m12/ledger-mappings/{mapping.MappingId}", mapping);
    }

    public async Task<ApplicationResult> DeactivateLedgerMappingAsync(
        Guid actorUserId, Guid tenantId, Guid mappingId, M12LedgerMappingDeactivateRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var mapping = await db.Set<M12LedgerMapping>().SingleOrDefaultAsync(x => x.MappingId == mappingId, ct);
        if (mapping is null) return ApplicationResult.NotFound();
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == mapping.BranchId))
            return ApplicationResult.Forbid();
        if (mapping.Version != request.Version || !mapping.IsActive)
            return ApplicationResult.Conflict(new { detail = "The mapping changed or is already inactive." });

        mapping.IsActive = false;
        mapping.Version++;
        db.Add(new M12LedgerMappingEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            MappingId = mapping.MappingId,
            ActorUserId = actorUserId,
            EventType = "Ledger mapping deactivated",
            DetailJson = JsonSerializer.Serialize(new { reason = request.Reason.Trim(), mapping.LedgerCode }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { mapping.MappingId, mapping.IsActive, mapping.Version });
    }

    // ── BR-M12-08: Year-End Close Wizard ─────────────────────────────────────
    public async Task<ApplicationResult> YearEndCloseAsync(
        Guid actorUserId, Guid tenantId, M12YearEndCloseRequest request, CancellationToken ct)
    {
        // FY is e.g. 2026, meaning April 1, 2025 to March 31, 2026
        var fyStart = new DateOnly(request.FiscalYear - 1, 4, 1);
        var fyEnd = new DateOnly(request.FiscalYear, 3, 31);

        // Verify all periods in the fiscal year are locked
        var unlockedPeriods = await db.Set<M12FinancialPeriod>().AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.PeriodStart >= fyStart && x.PeriodEnd <= fyEnd && !x.IsLocked)
            .AnyAsync(ct);

        if (unlockedPeriods)
            return ApplicationResult.Conflict(new { detail = "All periods in the fiscal year must be locked before performing year-end close." });

        // Verify Retained Earnings account exists
        var tenantRow = await db.Set<Tenant>().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenantRow);
        var hasAccount = (setup.Ledgers ?? []).Any(x => x.Code.Equals(request.RetainedEarningsLedgerCode, StringComparison.OrdinalIgnoreCase) && x.IsActive);

        if (!hasAccount)
            return ApplicationResult.Conflict(new { detail = $"Retained earnings account '{request.RetainedEarningsLedgerCode}' was not found or is inactive." });

        // Record Year-End Close event
        db.Add(new M12PeriodEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            PeriodStart = fyStart,
            ActorUserId = actorUserId,
            EventType = "YearEndClosed",
            Reason = request.Reason.Trim(),
            OccurredAt = DateTimeOffset.UtcNow
        });

        // Ensure next FY's opening period exists (April 1 to April 30 of request.FiscalYear)
        var nextPeriodStart = new DateOnly(request.FiscalYear, 4, 1);
        var nextPeriodEnd = new DateOnly(request.FiscalYear, 4, 30);
        var nextPeriodExists = await db.Set<M12FinancialPeriod>()
            .AnyAsync(x => x.TenantId == tenantId && x.PeriodStart == nextPeriodStart, ct);

        if (!nextPeriodExists)
        {
            db.Add(new M12FinancialPeriod
            {
                TenantId = tenantId,
                PeriodStart = nextPeriodStart,
                PeriodEnd = nextPeriodEnd,
                IsLocked = false
            });
        }

        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { request.FiscalYear, ClosedPeriod = $"{fyStart:yyyy-MM-dd} to {fyEnd:yyyy-MM-dd}", NextPeriodStarted = true });
    }
}
