namespace Berynx.Application.Reports;

public interface IReportsReadStore
{
    Task<M16ReportResult?> BuildReportAsync(
        string code,
        DateOnly start,
        DateOnly end,
        Guid? branchId,
        Guid? customerId,
        Guid? siteId,
        Guid? productId,
        string? ageingBucket,
        GoodsReceivedNotBilledFilter? goodsReceivedFilter,
        Guid actorUserId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        CancellationToken ct);
}
