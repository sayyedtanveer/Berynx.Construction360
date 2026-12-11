namespace Berynx.Application.Receivables;

public interface IReceivablesReadStore
{
    Task<object> GetReceiptOptionsAsync(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> GetStatementOptionsAsync(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> GetOpenInvoicesAsync(Guid customerId, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object?> GetCustomerStatementAsync(Guid customerId, Guid? branchId, DateOnly? from, DateOnly? to, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> ListReceiptsAsync(Guid? customerId, string? status, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object> ListNotesAsync(string? noteType, Guid? customerId, string? status, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<M11ReceiptRecord?> GetReceiptRecordAsync(Guid receiptId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<M11NoteRecord?> GetNoteRecordAsync(Guid noteId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Bank reconciliation workspace (BR-M11-11)
    Task<object> GetUnreconciledReceiptsAsync(Guid? branchId, DateOnly? from, DateOnly? to, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}
