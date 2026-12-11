namespace Berynx.Application.Reports;

public static class ReceivableAgeing
{
    public const string ReportCode = "R-A01";
    public const string Current = "Current";
    public const string Days1To30 = "1–30 days overdue";
    public const string Days31To60 = "31–60 days overdue";
    public const string Days61To90 = "61–90 days overdue";
    public const string DaysOver90 = "Over 90 days overdue";
    public const string NoDueDate = "Due date missing";

    public static bool IsBucket(string value) => value is
        Current or Days1To30 or Days31To60 or Days61To90 or DaysOver90 or NoDueDate;

    public static string Bucket(DateOnly asOf, DateOnly? dueDate) => dueDate is null ? NoDueDate :
        (asOf.DayNumber - dueDate.Value.DayNumber) switch
        {
            <= 0 => Current,
            <= 30 => Days1To30,
            <= 60 => Days31To60,
            <= 90 => Days61To90,
            _ => DaysOver90
        };
}

public sealed record M16ReportResult(
    string ReportCode, DateOnly From, DateOnly To, DateTimeOffset LastRefreshedAt,
    IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows,
    IReadOnlyDictionary<string, object?> Totals, IReadOnlyList<Guid>? SourceRecordIds = null,
    string? SnapshotToken = null);

public sealed record GoodsReceivedNotBilledFilter(string? Supplier, string? Product, int? MinimumAgeDays)
{
    public const string ReportCode = "R-P03";
}
