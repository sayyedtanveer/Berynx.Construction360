using Berynx.Application.Reports;
using Berynx.Application.Reports.Queries;

namespace Berynx.Api.Reports;

public static class ReportsEndpoints
{
    public static void MapReportsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/catalog", async (ReportQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetReportCatalogQuery(), ct)));

        api.MapGet("/reports/{code}", async (
            string code, DateOnly? from, DateOnly? to, Guid? branchId, Guid? customerId,
            Guid? siteId, Guid? productId, string? ageingBucket, string? supplier, string? product, int? minimumAgeDays,
            ReportQueryHandlers handlers, CancellationToken ct) =>
        {
            var result = await handlers.Handle(
                new GetReportQuery(code, from, to, branchId, customerId, siteId, productId, ageingBucket,
                    GoodsReceivedFilter(supplier, product, minimumAgeDays)), ct);
            return result is null
                ? Results.NotFound(new { detail = "Report is not implemented yet." })
                : Results.Ok(result);
        });

        api.MapGet("/reports/{code}/export.csv", async (
            string code, DateOnly? from, DateOnly? to, Guid? branchId, Guid? customerId,
            Guid? siteId, Guid? productId, string? ageingBucket, string? snapshot,
            string? supplier, string? product, int? minimumAgeDays, ReportQueryHandlers handlers, CancellationToken ct) =>
        {
            try
            {
                var export = await handlers.Handle(
                    new ExportReportCsvQuery(code, from, to, branchId, customerId, siteId, productId, ageingBucket, snapshot,
                        GoodsReceivedFilter(supplier, product, minimumAgeDays)), ct);
                return export is null
                    ? Results.NotFound(new { detail = "Report is not implemented yet." })
                    : Results.File(export.Content, "text/csv; charset=utf-8", export.FileName);
            }
            catch (ReportSnapshotChangedException)
            {
                return Results.Conflict(new { detail = "The report changed since it was displayed. Run it again before exporting." });
            }
        });
    }

    private static GoodsReceivedNotBilledFilter? GoodsReceivedFilter(string? supplier, string? product, int? minimumAgeDays) =>
        supplier is null && product is null && minimumAgeDays is null
            ? null : new GoodsReceivedNotBilledFilter(supplier?.Trim(), product?.Trim(), minimumAgeDays);
}
