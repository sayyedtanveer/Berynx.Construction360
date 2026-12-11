using Berynx.Application.Common;

namespace Berynx.Application.Receivables;

public interface IReceivablesWriteStore
{
    Task<ApplicationResult> CreateReceiptDraftAsync(Guid actorUserId, Guid tenantId, M11ReceiptDraftRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> PostReceiptAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11ReceiptPostRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> CancelReceiptAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11ReceiptCancelRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> ChequeActionAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11ChequeActionRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> RefundAdvanceAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11AdvanceRefundRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> CreateNoteDraftAsync(Guid actorUserId, Guid tenantId, M11NoteDraftRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> PostNoteAsync(Guid actorUserId, Guid tenantId, Guid noteId, M11NoteActionRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> CancelNoteAsync(Guid actorUserId, Guid tenantId, Guid noteId, M11NoteActionRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<ApplicationResult> CreatePromiseAsync(Guid actorUserId, Guid tenantId, M11PromiseWrite request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Bank reconciliation (BR-M11-11)
    Task<ApplicationResult> ReconcileReceiptAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11ReconcileReceiptRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Write-off approval (BR-M11-08)
    Task<ApplicationResult> WriteOffReceiptAsync(Guid actorUserId, Guid tenantId, Guid receiptId, M11WriteOffRequest request, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}
