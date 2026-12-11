using Berynx.Domain.Accounting;

namespace Berynx.Application.Accounting;

public sealed record M12PostVoucherRequest(
    string VoucherType, Guid BranchId, DateOnly VoucherDate, string Narration,
    string IdempotencyKey, IReadOnlyList<M12LineDraft> Lines);

public sealed record M12PostCommand(
    Guid TenantId, Guid ActorUserId, Guid BranchId, DateOnly VoucherDate,
    string VoucherType, string SourceModule, Guid? SourceEntityId,
    string IdempotencyKey, string Narration, IReadOnlyList<M12LineDraft> Lines,
    bool IsManual, Guid? ReversalOfVoucherId = null);

public sealed record M12PostedVoucher(Guid VoucherId, string Number, decimal TotalDebit, decimal TotalCredit);

public sealed record M12ReverseVoucherRequest(string Reason, DateOnly? ReversalDate = null);

public sealed record M12UnlockPeriodRequest(DateOnly PeriodStart, string Reason);

public sealed record M12AccountWrite(long Version, string Code, string Name, string Group);

public sealed record M12AccountDeactivate(long Version, string Reason);

public sealed record M12AccountRename(long Version, string Name);

public sealed record M12LedgerMappingCreateRequest(
    string MappingCode, Guid BranchId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string LedgerCode);

public sealed record M12LedgerMappingDeactivateRequest(long Version, string Reason);

public interface IM12PostingEngine
{
    Task<M12PostedVoucher> PostAsync(M12PostCommand command, CancellationToken cancellationToken);
}

// Year-end close wizard (BR-M12-08)
public sealed record M12YearEndCloseRequest(
    int FiscalYear,
    string RetainedEarningsLedgerCode,
    string Reason,
    long Version);

// Tally XML export (BR-M12-10)
public sealed record M12TallyExportQuery(Guid TenantId, DateOnly From, DateOnly To);
