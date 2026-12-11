namespace Berynx.Application.Procurement;

public interface IProcurementReadStore
{
    Task<object> ListPurchaseOrdersAsync(
        Guid actorUserId, int page, int pageSize, string? status, Guid? supplierPartyId, Guid? salesOrderId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> viewScopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes, CancellationToken ct);

    Task<ProcurementScopeContext?> GetPurchaseOrderScopeAsync(Guid purchaseOrderId, CancellationToken ct);

    Task<object?> GetPurchaseOrderDetailAsync(Guid purchaseOrderId, bool canViewCost, bool canPostSupplierInvoice,
        bool canReverseSupplierInvoice, CancellationToken ct);

    Task<object> GetPurchaseRateHistoryAsync(Guid supplierPartyId, Guid productId, CancellationToken ct);

    Task<object> ListPayablesAsync(Guid actorUserId, int page, int pageSize, string? search,
        string? due, bool msmeOnly, Guid? supplierId, Guid? branchId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> viewScopes,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> costScopes, CancellationToken ct);

    Task<SupplierStatementOptions> GetStatementOptionsAsync(Guid? branchId,
        IReadOnlyList<IReadOnlyList<(string ScopeType, Guid? ScopeId)>> grants, CancellationToken ct);
    Task<SupplierStatement?> GetSupplierStatementAsync(Guid branchId, Guid supplierId,
        DateOnly from, DateOnly to, DateOnly today, int page, bool export, CancellationToken ct);

    Task<object> GetReceiptTolerancesAsync(CancellationToken ct);

    Task<object> ListGoodsReceiptsAsync(
        Guid actorUserId, int page, int pageSize, string? status, Guid? supplierPartyId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ProcurementScopeContext?> GetGoodsReceiptScopeAsync(Guid goodsReceiptId, CancellationToken ct);

    Task<object?> GetGoodsReceiptDetailAsync(Guid goodsReceiptId, CancellationToken ct);
}

public sealed record ProcurementScopeContext(Guid? BranchId, Guid OwnerUserId);
