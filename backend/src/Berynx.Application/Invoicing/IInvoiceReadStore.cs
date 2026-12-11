namespace Berynx.Application.Invoicing;

public interface IInvoiceReadStore
{
    Task<object> GetEligibleChallansAsync(
        Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<object> ListInvoicesAsync(
        string? status, Guid? branchId, int page, int pageSize,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<InvoiceDetailReadModel?> GetInvoiceDetailAsync(Guid invoiceId, CancellationToken ct);

    Task<object> GetSettingsAsync(CancellationToken ct);
    // Pro-forma preview (BR-M10-12)
    Task<object> GetProformaPreviewAsync(Guid[] challanIds, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    // Bulk invoice candidates (US-M10-06)
    Task<object> GetBulkInvoiceCandidatesAsync(Guid branchId, DateOnly invoiceDate, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}

public sealed record InvoiceDetailReadModel(
    Guid BranchId,
    object Payload);
