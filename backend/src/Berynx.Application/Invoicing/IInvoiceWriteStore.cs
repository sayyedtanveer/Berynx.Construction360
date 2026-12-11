using Berynx.Application.Common;

namespace Berynx.Application.Invoicing;

public interface IInvoiceWriteStore
{
    Task<ApplicationResult> CreateDraftAsync(
        Guid actorUserId, Guid tenantId, M10CreateDraftRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> CancelDraftAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> PostInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> CancelPostedInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10InvoiceActionRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> RecordEInvoiceAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10RecordEInvoiceRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> CancelIrnAsync(
        Guid actorUserId, Guid tenantId, Guid invoiceId, M10CancelIrnRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> UpdateSettingsAsync(
        Guid actorUserId, M10UpdateSettingsRequest request, CancellationToken ct);
    // Bulk invoice run (US-M10-06)
    Task<ApplicationResult> RunBulkInvoiceAsync(
        Guid actorUserId, Guid tenantId, M10BulkInvoiceRunRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}
