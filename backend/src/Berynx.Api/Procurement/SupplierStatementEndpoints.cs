using System.Globalization;
using System.Text;
using Berynx.Api.Common;
using Berynx.Application.Procurement;

namespace Berynx.Api.Procurement;

public static class SupplierStatementEndpoints
{
    public static void MapSupplierStatementEndpoints(this RouteGroupBuilder procurement)
    {
        var api = procurement.MapGroup("/supplier-statements");
        api.MapGet("/options", async (SupplierStatementHandler handler, Guid? branchId, CancellationToken ct) =>
            (await handler.Options(branchId, ct)).ToHttpResult());
        api.MapGet("", async (SupplierStatementHandler handler, Guid branchId, Guid supplierId,
            DateOnly from, DateOnly to, CancellationToken ct, int page = 1) =>
            (await handler.Statement(branchId, supplierId, from, to, page, false, ct)).ToHttpResult());
        api.MapGet("/export.csv", async (SupplierStatementHandler handler, Guid branchId, Guid supplierId,
            DateOnly from, DateOnly to, CancellationToken ct) =>
        {
            var result = await handler.Statement(branchId, supplierId, from, to, 1, true, ct);
            if (result.Payload is not SupplierStatement statement) return result.ToHttpResult();

            return Results.File(Encoding.UTF8.GetBytes(CreateCsv(statement)), "text/csv; charset=utf-8",
                $"supplier-statement-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
        });
    }

    private static string CreateCsv(SupplierStatement statement)
    {
        var csv = new StringBuilder();
        void Row(params string[] values) => csv.AppendLine(string.Join(",", values));
        Row("Verified procurement postings", Cell(statement.Branch), Cell(statement.Supplier));
        Row("Currency", "INR");
        Row("Period", Date(statement.From), Date(statement.To));
        Row("Opening balance", Number(statement.Opening));
        Row("Period debit", Number(statement.Debit));
        Row("Period credit", Number(statement.Credit));
        Row("Closing balance", Number(statement.Closing));
        Row("Date", "Voucher", "Movement", "Reference", "Debit", "Credit");
        foreach (var entry in statement.Entries)
            Row(Date(entry.Date), Cell(entry.Number), Cell(entry.Kind), Cell(entry.Reference),
                Number(entry.Debit), Number(entry.Credit));
        Row("Current open bill ageing as of", Date(statement.Ageing.AsOf));
        Row("Due today or later", Number(statement.Ageing.Current));
        Row("1–30 days overdue", Number(statement.Ageing.PastDue30));
        Row("31–60 days overdue", Number(statement.Ageing.PastDue60));
        Row("61–90 days overdue", Number(statement.Ageing.PastDue90));
        Row("Over 90 days overdue", Number(statement.Ageing.PastDueOver90));
        Row("Open bill total", Number(statement.Ageing.Total));
        return csv.ToString();
    }

    private static string Date(DateOnly value) => value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Number(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Cell(string value)
    {
        var sanitized = value.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
        if (sanitized.Length > 0 && sanitized[0] is '=' or '+' or '-' or '@' or '＝' or '＋' or '－' or '＠')
            sanitized = "'" + sanitized;
        return "\"" + sanitized.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
