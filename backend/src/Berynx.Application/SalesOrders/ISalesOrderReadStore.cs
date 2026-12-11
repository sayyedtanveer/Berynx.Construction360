namespace Berynx.Application.SalesOrders;

public interface ISalesOrderReadStore
{
    Task<object> GetDeliveryTolerancesAsync(CancellationToken ct);

    Task<object> ListOrdersAsync(
        Guid actorUserId, string? q, string? status, Guid? customerId, Guid? siteId,
        Guid? productId, Guid? branchId, DateOnly? from, DateOnly? to,
        int page, int pageSize, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<SalesOrderScopeContext?> GetOrderScopeContextAsync(Guid orderId, CancellationToken ct);

    Task<object?> GetOrderDetailAsync(Guid orderId, bool canViewCost, CancellationToken ct);

    Task<string?> GetConfirmationHtmlAsync(Guid orderId, CancellationToken ct);

    Task<PendingOrdersReportOutput> GetPendingOrdersReportAsync(
        Guid actorUserId, Guid? customerId, Guid? siteId, Guid? productId, Guid? branchId,
        bool exportCsv, bool canViewCost, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}

public sealed record SalesOrderScopeContext(Guid? BranchId, Guid SalesOwnerUserId, Guid[] PreferredPlantIds);

public sealed record PendingOrdersReportOutput(bool IsCsv, object? JsonPayload, byte[]? CsvBytes);
