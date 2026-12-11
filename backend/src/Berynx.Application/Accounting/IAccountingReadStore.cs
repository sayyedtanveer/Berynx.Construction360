namespace Berynx.Application.Accounting;

public interface IAccountingReadStore
{
    Task<object> GetAccountsAsync(CancellationToken ct);
    Task<object> GetVouchersAsync(Guid? branchId, DateOnly? from, DateOnly? to, int page, int pageSize, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<VoucherDetailReadModel?> GetVoucherDetailAsync(Guid voucherId, CancellationToken ct);
    Task<object> GetTrialBalanceAsync(DateOnly? asOf, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> GetLedgerBookAsync(string? ledgerCode, Guid? branchId, DateOnly? from, DateOnly? to, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> GetFinancialStatementsAsync(DateOnly? from, DateOnly? to, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> GetPeriodsAsync(CancellationToken ct);
    Task<object> GetLedgerMappingsAsync(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Tally XML export (BR-M12-10)
    Task<string> GetTallyXmlExportAsync(Guid tenantId, DateOnly from, DateOnly to, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}

public sealed record VoucherDetailReadModel(Guid BranchId, object Payload);
