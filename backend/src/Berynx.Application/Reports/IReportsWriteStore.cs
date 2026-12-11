namespace Berynx.Application.Reports;

public interface IReportsWriteStore
{
    Task LogExportAsync(
        Guid tenantId,
        Guid userId,
        string reportCode,
        DateOnly from,
        DateOnly to,
        Guid? branchId,
        Guid? customerId,
        Guid? siteId,
        Guid? productId,
        string? ageingBucket,
        GoodsReceivedNotBilledFilter? goodsReceivedFilter,
        int rowCount,
        CancellationToken ct);
}
