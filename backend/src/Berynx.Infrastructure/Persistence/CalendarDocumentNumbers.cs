using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Persistence;

internal enum CalendarDocument
{
    Enquiry,
    Quotation,
    SalesOrder,
    Product
}

internal static class CalendarDocumentNumbers
{
    public static async Task<string> Assign(
        BerynxDbContext db, Guid tenantId, CalendarDocument document, int year, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("A document transaction is required.");

        var documentCode = document.ToString();
        var sequences = await db.Database.SqlQuery<long>($"""
            INSERT INTO m04_number_counter ("TenantId", "DocumentCode", "CalendarYear", "NextNumber")
            VALUES ({tenantId}, {documentCode}, {year}, 2)
            ON CONFLICT ("TenantId", "DocumentCode", "CalendarYear")
            DO UPDATE SET "NextNumber" = m04_number_counter."NextNumber" + 1
            RETURNING "NextNumber" - 1 AS "Value"
            """).ToListAsync(ct);
        return Format(document, year, sequences.Single());
    }

    internal static string Format(CalendarDocument document, int year, long sequence)
    {
        var prefix = document switch
        {
            CalendarDocument.Enquiry => "ENQ",
            CalendarDocument.Quotation => "QT",
            CalendarDocument.SalesOrder => "SO",
            CalendarDocument.Product => "PRD",
            _ => throw new ArgumentOutOfRangeException(nameof(document))
        };
        return FormattableString.Invariant($"{prefix}-{year}-{sequence:D6}");
    }
}
