using System.Globalization;
using System.Text;
using System.Text.Json;
using Berynx.Api.Common;
using Berynx.Application.Common;
using Berynx.Application.Gst;
using Berynx.Application.Gst.Commands;
using Berynx.Application.Gst.Queries;

namespace Berynx.Api.Gst;

public static class GstReturnEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapGstReturnEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/workspace", async (DateOnly periodStart, GstQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetGstWorkspaceQuery(periodStart), ct)));

        api.MapGet("/gstr1/export", async (DateOnly periodStart, GstQueryHandlers handlers, CancellationToken ct) =>
            Results.Json(await handlers.Handle(new ExportGstr1Query(periodStart), ct), Json));

        api.MapGet("/purchase-tax/export.csv", async (DateOnly periodStart, GstQueryHandlers handlers, CancellationToken ct) =>
        {
            const int maxRows = 10000;
            if (periodStart.Day != 1 || periodStart.Year == DateOnly.MaxValue.Year && periodStart.Month == 12)
                return Results.BadRequest(new { detail = "Choose the first day of a valid GST month." });

            var rows = await handlers.Handle(new ExportPurchaseTaxQuery(periodStart, maxRows + 1), ct);
            if (rows.Length > maxRows)
                return Results.Conflict(new { detail = "This GST export exceeds 10,000 rows. Ask a branch-scoped exporter to generate the register." });

            var csv = new StringBuilder();
            csv.AppendLine("Supplier,Supplier bill,Bill date,Voucher,Voucher date,Branch ID,Movement,Booked eligible tax INR,Booked ineligible tax INR");
            foreach (var row in rows)
            {
                csv.AppendLine(string.Join(",", CsvField.QuoteText(row.SupplierName),
                    CsvField.QuoteText(row.SupplierInvoiceNumber), row.SupplierInvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    CsvField.QuoteText(row.VoucherNumber), row.VoucherDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    row.BranchId.ToString("D"), row.IsReversal ? "Reversal" : "Purchase posting",
                    row.BookedEligibleTax.ToString("0.00", CultureInfo.InvariantCulture),
                    row.BookedIneligibleTax.ToString("0.00", CultureInfo.InvariantCulture)));
            }
            return Results.File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8",
                $"booked-purchase-tax-{periodStart:yyyy-MM}.csv");
        });

        api.MapPost("/exceptions/review", async (M13ExceptionReviewRequest request,
            GstCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ReviewGstExceptionCommand(request), ct)).ToHttpResult());

        api.MapPost("/periods/filed", async (M13MarkFiledRequest request,
            GstCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new MarkGstPeriodFiledCommand(request), ct)).ToHttpResult());
    }
}
