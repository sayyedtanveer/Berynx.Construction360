using System.Globalization;
using System.Text;
using Berynx.Application.Common;
using Berynx.Application.Gst;
using Berynx.Application.Gst.Queries;

namespace Berynx.Api.Gst;

public static class GstDocumentRegisterEndpoints
{
    public static void MapGstDocumentRegisterEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/document-register", async (DateOnly periodStart, string? irnStatus, string? ewayStatus,
            GstQueryHandlers handlers, CancellationToken ct, int page = 1) =>
        {
            var filter = new GstDocumentRegisterFilter(periodStart, irnStatus, ewayStatus);
            if (!IsValid(filter)) return Results.BadRequest(new { detail = "Choose a valid GST month and document status." });
            return Results.Ok(await handlers.Handle(new GetGstDocumentRegisterQuery(filter, page), ct));
        });

        api.MapGet("/document-register/export.csv", async (DateOnly periodStart, string? irnStatus, string? ewayStatus,
            GstQueryHandlers handlers, CancellationToken ct) =>
        {
            var filter = new GstDocumentRegisterFilter(periodStart, irnStatus, ewayStatus);
            if (!IsValid(filter)) return Results.BadRequest(new { detail = "Choose a valid GST month and document status." });
            const int maxRows = 10000;
            var export = await handlers.Handle(new ExportGstDocumentRegisterQuery(filter, maxRows + 1), ct);
            if (export.Rows.Length > maxRows)
                return Results.Conflict(new { detail = "This document register exceeds 10,000 rows. Choose a status filter." });
            return Results.File(Encoding.UTF8.GetBytes(BuildCsv(export)), "text/csv; charset=utf-8",
                $"gst-document-register-{periodStart:yyyy-MM}.csv");
        });
    }

    private static bool IsValid(GstDocumentRegisterFilter filter) =>
        filter.PeriodStart.Day == 1 && filter.PeriodStart != new DateOnly(9999, 12, 1) &&
        filter.IrnStatus is null or "recorded" or "required-missing" or "cancelled" or "not-recorded" &&
        filter.EwayStatus is null or "not-recorded" or "validity-not-recorded" or "validity-current" or "validity-ended";

    private static string BuildCsv(GstDocumentRegisterExport export)
    {
        var csv = new StringBuilder();
        csv.AppendLine("Invoice ID,Invoice number,Invoice date,Branch ID,Customer,Invoice status,Recorded e-invoice status,IRN status,IRN,Acknowledgement number,Acknowledged at UTC,IRN cancellation recorded at UTC,E-way bill number,Recorded valid until UTC,E-way bill validity,Register checked at UTC");
        foreach (var row in export.Rows)
        {
            csv.AppendLine(string.Join(",", row.InvoiceId.ToString("D"), CsvField.QuoteText(row.Number),
                row.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), row.BranchId.ToString("D"),
                CsvField.QuoteText(row.CustomerName), CsvField.QuoteText(row.InvoiceStatus),
                CsvField.QuoteText(row.RecordedEInvoiceStatus), row.IrnStatus,
                CsvField.QuoteText(row.Irn ?? ""), CsvField.QuoteText(row.AckNumber ?? ""), Timestamp(row.AckAt),
                Timestamp(row.IrnCancelledAt), CsvField.QuoteText(row.EwayBillNumber ?? ""),
                Timestamp(row.EwayBillValidUntil), row.EwayStatus, Timestamp(export.AsOf)));
        }
        return csv.ToString();
    }

    private static string Timestamp(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) ?? "";
}
