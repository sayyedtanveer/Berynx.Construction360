using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Reports.Queries;

public sealed record GetReportCatalogQuery;
public sealed record GetReportQuery(
    string Code, DateOnly? From, DateOnly? To, Guid? BranchId,
    Guid? CustomerId, Guid? SiteId, Guid? ProductId, string? AgeingBucket = null,
    GoodsReceivedNotBilledFilter? GoodsReceivedFilter = null);
public sealed record ExportReportCsvQuery(
    string Code, DateOnly? From, DateOnly? To, Guid? BranchId,
    Guid? CustomerId, Guid? SiteId, Guid? ProductId, string? AgeingBucket = null, string? Snapshot = null,
    GoodsReceivedNotBilledFilter? GoodsReceivedFilter = null);

public sealed record ReportCsvExport(byte[] Content, string FileName);
public sealed class ReportSnapshotChangedException : Exception { }

public sealed class ReportQueryHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IReportsReadStore readStore,
    IReportsWriteStore writeStore)
{
    private const string ViewPermission = "m16.reports.view";
    private const string ExportPermission = "m16.reports.export";
    private const string ReceiptPermission = "m11.receipts.view";
    private const string InvoicePermission = "m10.invoices.view";
    private const string GoodsReceiptPermission = "m07.goods_receipts.view";
    private const string CostPermission = "global.view_cost";
    private static readonly string[] Supported = ["R-S03", "R-D01", "R-D04", "R-X01", ReceivableAgeing.ReportCode];

    public async Task<object> Handle(GetReportCatalogQuery _, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M16", ViewPermission, ct);
        var receiptScopes = await access.Scopes(user.UserId, GoodsReceiptPermission, ct);
        var costScopes = await access.Scopes(user.UserId, CostPermission, ct);
        var reportScopes = await access.Scopes(user.UserId, ViewPermission, ct);
        var available = Supported;
        if (WholeBranchIntersection(receiptScopes, costScopes, reportScopes).Count > 0)
        {
            try
            {
                await access.RequireModule("M07", cancellationToken: ct);
                available = [..Supported, GoodsReceivedNotBilledFilter.ReportCode];
            }
            catch (UnauthorizedAccessException)
            {
                // Reports can be enabled without Procurement.
            }
        }
        return new
        {
            available,
            pending = new[]
            {
                "Sales register, customer/product sales, quotation analytics, enquiry funnel",
                "Purchase register and rate history",
                "Payable ageing, collections, retention",
                "Profitability and margin reconciliation",
                "Trial balance/P&L/balance sheet and cash books",
                "GST portal packs, audit/login, saved views, scheduled email, Excel/PDF export"
            }
        };
    }

    public async Task<M16ReportResult?> Handle(GetReportQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var result = await ReadReport(query, actor.UserId, forExport: false, ct);
        return result is null ? null : result with { SnapshotToken = CalculateSnapshot(result, query) };
    }

    private async Task<M16ReportResult?> ReadReport(GetReportQuery query, Guid actorId, bool forExport, CancellationToken ct)
    {
        await access.Require("M16", ViewPermission, ct);
        var goodsReceived = query.Code.Equals(GoodsReceivedNotBilledFilter.ReportCode, StringComparison.OrdinalIgnoreCase);
        if (!goodsReceived && !Supported.Contains(query.Code, StringComparer.OrdinalIgnoreCase)) return null;

        var ageing = query.Code.Equals(ReceivableAgeing.ReportCode, StringComparison.OrdinalIgnoreCase);
        var currentDate = ageing || goodsReceived
            ? DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime)
            : DateOnly.FromDateTime(DateTime.UtcNow);
        var end = query.To ?? (ageing || goodsReceived ? query.From ?? currentDate : currentDate);
        var start = query.From ?? (ageing || goodsReceived ? end : new DateOnly(currentDate.Year, currentDate.Month, 1));
        if (start > end || end.DayNumber - start.DayNumber > 370)
            throw new ValidationException("Report period is invalid or exceeds 371 days.");
        if (ageing && (start != end || end == default || end > currentDate || query.SiteId.HasValue || query.ProductId.HasValue))
            throw new ValidationException("Choose one ageing date through today, with optional branch and customer filters.");
        if (query.AgeingBucket is { } bucket && (!ageing || !ReceivableAgeing.IsBucket(bucket)))
            throw new ValidationException("Choose a valid receivable ageing bucket.");
        if (goodsReceived && (start != end || end == default || end > currentDate || query.CustomerId.HasValue || query.SiteId.HasValue))
            throw new ValidationException("Choose one goods receipt ageing date through today and use the supplier and product filters.");
        if (query.GoodsReceivedFilter is { } filter && (!goodsReceived || filter.MinimumAgeDays < 0 ||
            filter.Supplier?.Length > 240 || filter.Product?.Length > 240))
            throw new ValidationException("Use supplier and product searches of up to 240 characters and a non-negative minimum age.");

        var scopes = await access.Scopes(actorId, ViewPermission, ct);
        if (ageing)
        {
            await access.Require("M11", ReceiptPermission, ct);
            await access.Require("M10", InvoicePermission, ct);
            scopes = WholeBranchIntersection(scopes, await access.Scopes(actorId, ReceiptPermission, ct),
                await access.Scopes(actorId, InvoicePermission, ct));
            if (scopes.Count == 0) return null;
        }
        if (goodsReceived)
        {
            await access.Require("M07", GoodsReceiptPermission, ct);
            await access.Require("M07", CostPermission, ct);
            scopes = WholeBranchIntersection(scopes, await access.Scopes(actorId, GoodsReceiptPermission, ct),
                await access.Scopes(actorId, CostPermission, ct));
            if (scopes.Count == 0) return null;
        }
        if (query.BranchId is { } branch && !CoversBranch(scopes, branch)) return null;

        if (forExport)
        {
            var exportScopes = await access.Scopes(actorId, ExportPermission, ct);
            if (!CoversResult(exportScopes, scopes, query.BranchId))
                throw new UnauthorizedAccessException("Export scope does not cover this report. Choose a branch within your export access.");
        }

        return await readStore.BuildReportAsync(query.Code, start, end, query.BranchId, query.CustomerId,
            query.SiteId, query.ProductId, query.AgeingBucket, query.GoodsReceivedFilter, actorId, scopes, ct);
    }

    public async Task<ReportCsvExport?> Handle(ExportReportCsvQuery query, CancellationToken ct)
    {
        await access.Require("M16", ExportPermission, ct);
        var actor = await access.CurrentUser(ct);
        var criteria = new GetReportQuery(query.Code, query.From, query.To, query.BranchId,
            query.CustomerId, query.SiteId, query.ProductId, query.AgeingBucket, query.GoodsReceivedFilter);
        var result = await ReadReport(criteria, actor.UserId, forExport: true, ct);
        if (result is null) return null;
        if (query.Snapshot is { } expected && !StringComparer.Ordinal.Equals(expected, CalculateSnapshot(result, criteria)))
            throw new ReportSnapshotChangedException();

        var builder = new StringBuilder();
        builder.AppendLine(string.Join(",", result.Columns.Select(CsvField.QuoteText)));
        foreach (var row in result.Rows)
            builder.AppendLine(string.Join(",", result.Columns.Select(column =>
                CsvCell(row.TryGetValue(column, out var value) ? value : null))));
        builder.AppendLine(string.Join(",", result.Columns.Select(column =>
            CsvCell(result.Totals.TryGetValue(column, out var value) ? value :
                column == result.Columns.FirstOrDefault() ? "TOTAL" : null))));

        await writeStore.LogExportAsync(
            tenant.TenantId, actor.UserId, query.Code, result.From, result.To,
            query.BranchId, query.CustomerId, query.SiteId, query.ProductId, query.AgeingBucket, query.GoodsReceivedFilter,
            result.Rows.Count, ct);

        return new ReportCsvExport(
            Encoding.UTF8.GetBytes(builder.ToString()),
            $"{query.Code.ToLowerInvariant()}-{result.From:yyyyMMdd}-{result.To:yyyyMMdd}.csv");
    }

    private static string CsvCell(object? value) => value switch
    {
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        decimal number => number.ToString(CultureInfo.InvariantCulture),
        int count => count.ToString(CultureInfo.InvariantCulture),
        _ => CsvField.QuoteText(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "")
    };

    private static string CalculateSnapshot(M16ReportResult result, GetReportQuery criteria) => Convert.ToHexString(
        SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            result.ReportCode, result.From, result.To, result.Columns, result.Rows, result.Totals, result.SourceRecordIds,
            criteria.BranchId, criteria.CustomerId, criteria.SiteId, criteria.ProductId, criteria.AgeingBucket, criteria.GoodsReceivedFilter
        })));

    private static IReadOnlyList<(string ScopeType, Guid? ScopeId)> WholeBranchIntersection(
        params IReadOnlyList<(string ScopeType, Guid? ScopeId)>[] grants)
    {
        if (grants.All(HasAll)) return [("All", null)];
        return grants.SelectMany(scopes => scopes)
            .Where(scope => scope.ScopeType == "Branch" && scope.ScopeId.HasValue)
            .Distinct()
            .Where(scope => grants.All(scopes => CoversBranch(scopes, scope.ScopeId!.Value)))
            .ToArray();
    }

    private static bool CoversResult(IReadOnlyList<(string ScopeType, Guid? ScopeId)> export,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> view, Guid? branch)
    {
        if (HasAll(export)) return true;
        if (branch is { } selected) return CoversBranch(export, selected);
        return view.Count > 0 && view.All(scope => scope.ScopeType switch
        {
            "All" => false,
            "Branch" when scope.ScopeId is { } id => CoversBranch(export, id),
            "Own" => export.Any(item => item.ScopeType == "Own"),
            _ => true
        });
    }

    private static bool CoversBranch(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid branch) =>
        HasAll(scopes) || scopes.Contains(("Branch", branch));

    private static bool HasAll(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes) =>
        scopes.Any(scope => scope.ScopeType == "All");
}
