using System.Text.Json;
using Berynx.Application.Reports;
using Berynx.Domain.Reports;
using Berynx.Infrastructure.Persistence;

namespace Berynx.Infrastructure.Reports;

public sealed class EfReportsWriteStore(BerynxDbContext db) : IReportsWriteStore
{
    public async Task LogExportAsync(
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
        CancellationToken ct)
    {
        db.Add(new M16ExportLog
        {
            TenantId = tenantId,
            ExportId = Guid.NewGuid(),
            UserId = userId,
            ReportCode = reportCode,
            FiltersJson = JsonSerializer.Serialize(new { from, to, branchId, customerId, siteId, productId, ageingBucket, goodsReceivedFilter }),
            RowCount = rowCount,
            ExportedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
