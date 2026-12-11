using Berynx.Application.Common;
using Berynx.Domain.Accounting;

namespace Berynx.Application.Accounting;

public interface IAccountingWriteStore
{
    Task<ApplicationResult> CreateAccountAsync(Guid actorUserId, M12AccountWrite request, CancellationToken ct);
    Task<ApplicationResult> RenameAccountAsync(Guid actorUserId, string code, M12AccountRename request, CancellationToken ct);
    Task<ApplicationResult> DeactivateAccountAsync(Guid actorUserId, string code, M12AccountDeactivate request, CancellationToken ct);
    Task<ApplicationResult> ReverseManualVoucherAsync(Guid actorUserId, Guid tenantId, Guid voucherId, M12ReverseVoucherRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> LockPeriodAsync(Guid actorUserId, Guid tenantId, M12FinancialPeriod request, CancellationToken ct);
    Task<ApplicationResult> UnlockPeriodAsync(Guid actorUserId, Guid tenantId, M12UnlockPeriodRequest request, CancellationToken ct);
    Task<ApplicationResult> CreateLedgerMappingAsync(Guid actorUserId, Guid tenantId, M12LedgerMappingCreateRequest request, CancellationToken ct);
    Task<ApplicationResult> DeactivateLedgerMappingAsync(Guid actorUserId, Guid tenantId, Guid mappingId, M12LedgerMappingDeactivateRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Year-end close (BR-M12-08)
    Task<ApplicationResult> YearEndCloseAsync(Guid actorUserId, Guid tenantId, M12YearEndCloseRequest request, CancellationToken ct);
}
