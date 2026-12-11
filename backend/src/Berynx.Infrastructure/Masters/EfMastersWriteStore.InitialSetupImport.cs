using System.ComponentModel.DataAnnotations;
using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Queries;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    internal sealed record InitialSheet(string EntityType, string[] Headers, List<ImportSourceRow> Rows);
    private sealed record InitialError(string Sheet, int RowNumber, string Message);
    private sealed record InitialSheetCheck(string EntityType, int ValidRows, int ErrorRows, int Created, int Skipped);
    private sealed record InitialSetupBatch(Guid Actor, string WorkbookHash, string ReferenceHash, InitialSheet[] Input,
        InitialSheetCheck[] Sheets, InitialError[] Errors);

    private async Task<object> PreviewInitialSetup(M02User user, ImportUploadFile file, CancellationToken ct)
    {
        await masters.RequireTenantWide(user, "masters.create", ct);
        if (file.Length is <= 0 or > 5_000_000 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new ValidationException("Upload an initial setup .xlsx workbook of up to 5 MB.");

        using var workbook = new MemoryStream();
        await file.Content.CopyToAsync(workbook, ct);
        var workbookHash = Convert.ToHexString(SHA256.HashData(workbook.GetBuffer().AsSpan(0, (int)workbook.Length)));
        workbook.Position = 0;
        InitialSheet[] input;
        try { input = await ReadInitialSetup(workbook, ct); }
        catch (Exception error) when (error is InvalidDataException or XmlException or ArgumentException)
        {
            throw new ValidationException("The workbook could not be read. Use the downloadable initial setup workbook.");
        }

        InitialSetupBatch report;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct))
        {
            report = await CheckInitialSetup(user, workbookHash, input, ct);
            await transaction.RollbackAsync(ct);
        }
        db.ChangeTracker.Clear();

        var batch = new M03ImportBatch
        {
            TenantId = user.TenantId, BatchId = Guid.NewGuid(), EntityType = FleetCommercialQueryHandlers.InitialSetupImportType,
            Status = "Preview", CreatedAt = DateTimeOffset.UtcNow, SnapshotJson = JsonSerializer.Serialize(report)
        };
        db.Add(batch);
        db.AddRange(report.Errors.Select(issue => new M03ImportRowError
        {
            TenantId = user.TenantId, BatchId = batch.BatchId, RowErrorId = Guid.NewGuid(),
            RowNumber = issue.RowNumber, Message = $"{issue.Sheet}: {issue.Message}"[..Math.Min(1000, issue.Sheet.Length + 2 + issue.Message.Length)],
            RowJson = "{}"
        }));
        masters.Audit(user, "Preview", "M03ImportBatch", batch.BatchId, null,
            new { batch.EntityType, report.WorkbookHash, sheets = report.Sheets, errorRows = report.Errors.Length });
        await db.SaveChangesAsync(ct);
        return new
        {
            batch.BatchId, batch.EntityType, validRows = report.Sheets.Sum(x => x.ValidRows), errorRows = report.Errors,
            duplicateWarnings = Array.Empty<object>(), duplicateHandlingOptions = new[] { "skip" }, sheets = report.Sheets
        };
    }

    private async Task<object> ConfirmInitialSetup(M02User user, M03ImportBatch batch, ConfirmImportWrite request,
        CancellationToken ct)
    {
        await masters.RequireTenantWide(user, "masters.create", ct);
        if (request.DuplicateHandling != "skip")
            throw new ValidationException("Initial setup skips existing masters. Use the authorized individual edit workflow to update them.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await db.Entry(batch).ReloadAsync(ct);
        var preview = JsonSerializer.Deserialize<InitialSetupBatch>(batch.SnapshotJson)
            ?? throw new ValidationException("The workbook preview is unavailable.");
        if (preview.Actor != user.UserId) throw new UnauthorizedAccessException("Open your own workbook preview.");
        if (batch.Status == "Confirmed") return InitialSetupResult(batch, preview.Sheets);
        if (batch.Status != "Preview" || preview.Errors.Length != 0 || preview.Input.Length == 0)
            throw new ValidationException("Resolve all workbook errors and preview it again before confirming.");

        var confirmed = await CheckInitialSetup(user, preview.WorkbookHash, preview.Input, ct);
        if (confirmed.Errors.Length != 0 || confirmed.ReferenceHash != preview.ReferenceHash ||
            !confirmed.Sheets.SequenceEqual(preview.Sheets))
            throw new ValidationException("Master data changed after preview. Upload and preview the workbook again.");

        batch.Status = "Confirmed";
        batch.ConfirmedAt = DateTimeOffset.UtcNow;
        batch.Version++;
        batch.SnapshotJson = JsonSerializer.Serialize(confirmed with { Input = [] });
        masters.Audit(user, "Confirm", "M03ImportBatch", batch.BatchId, new { status = "Preview" },
            new { batch.Status, confirmed.WorkbookHash, sheets = confirmed.Sheets });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return InitialSetupResult(batch, confirmed.Sheets);
    }

    private async Task<InitialSetupBatch> CheckInitialSetup(
        M02User user, string workbookHash, InitialSheet[] input, CancellationToken ct)
    {
        var reports = new List<InitialSheetCheck>();
        var errors = new List<InitialError>();
        var stagedIds = new Dictionary<Guid, string>();
        var references = new List<string>();
        foreach (var sheet in input)
        {
            var (batch, valid, invalid, _, _) = await PreviewImportRows(user, sheet.EntityType, sheet.Rows, sheet.Headers, ct);
            if (invalid.Count > 0)
            {
                errors.AddRange(invalid.Select(issue => new InitialError(sheet.EntityType, issue.RowNumber, issue.Message)));
                reports.Add(new(sheet.EntityType, valid, invalid.Count, 0, 0));
                continue;
            }

            try
            {
                await ConfirmImport(user, batch.BatchId, new ConfirmImportWrite("skip"), ct);
                var saved = JsonSerializer.Deserialize<ImportBatchData>(batch.SnapshotJson)!;
                CaptureSetupReferences(sheet.EntityType, saved, stagedIds, references);
                reports.Add(new(sheet.EntityType, valid, 0, saved.Undo.Length, valid - saved.Undo.Length));
            }
            catch (ValidationException error)
            {
                // Stop after a failed confirmation. An in-progress sheet can have staged EF changes.
                errors.Add(new(sheet.EntityType, 0, error.Message));
                reports.Add(new(sheet.EntityType, valid, 1, 0, 0));
                break;
            }
        }
        var referenceHash = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(references)));
        return new(user.UserId, workbookHash, referenceHash, input, reports.ToArray(), errors.ToArray());
    }

    private static void CaptureSetupReferences(string type, ImportBatchData saved,
        Dictionary<Guid, string> stagedIds, List<string> references)
    {
        for (var index = 0; index < saved.Rows.Length; index++)
        {
            var row = saved.Rows[index];
            foreach (var key in new[] { "customerpartyid", "branchid", "resolvedlinks", "resolvedlink" })
            {
                if (!row.TryGetValue(key, out var link))
                    continue;
                var stableLink = string.Join("/", link.Split('/').Select(value =>
                    Guid.TryParse(value, out var id) && stagedIds.TryGetValue(id, out var alias) ? alias : value));
                references.Add($"{type}/{index}/{key}/{stableLink}");
            }
        }
        for (var index = 0; index < saved.Undo.Length; index++)
        {
            var item = saved.Undo[index];
            if (item.Created && item.Id != Guid.Empty)
                stagedIds.Add(item.Id, $"{type}:{index}");
        }
    }

    private static object InitialSetupResult(M03ImportBatch batch, InitialSheetCheck[] sheets) => new
    {
        batch.BatchId, batch.Status, sheets, created = sheets.Sum(x => x.Created), skipped = sheets.Sum(x => x.Skipped), updated = 0
    };

    internal static async Task<InitialSheet[]> ReadInitialSetup(Stream stream, CancellationToken ct)
    {
        string[] names;
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
        {
            if (archive.Entries.Count > 200 || archive.Entries.Sum(x => x.Length) > 20_000_000 ||
                archive.GetEntry("xl/workbook.xml") is not { Length: <= 1_000_000 } definition)
                throw new ValidationException("Use the initial setup workbook with up to 20 MB of expanded content.");
            await using var workbookStream = definition.Open();
            var document = await XDocument.LoadAsync(workbookStream, LoadOptions.None, ct);
            XNamespace spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            names = document.Descendants(spreadsheet + "sheet").Select(x => (string?)x.Attribute("name") ?? "").ToArray();
        }
        var order = FleetCommercialQueryHandlers.InitialSetupSheetOrder;
        var tabs = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!tabs.Contains("Instructions") || tabs.Count != names.Length ||
            names.Any(name => !name.Equals("Instructions", StringComparison.OrdinalIgnoreCase) &&
            !order.Contains(name, StringComparer.OrdinalIgnoreCase)))
            throw new ValidationException("The workbook has duplicate or unsupported sheet names. Download the current template.");

        stream.Position = 0;
        var (_, instructionHeaders) = await ReadXlsx(stream, "Instructions", ct, allowEmpty: true);
        if (!instructionHeaders.SequenceEqual([NormalizeHeader(FleetCommercialQueryHandlers.InitialSetupVersion)]))
            throw new ValidationException("Download a current initial setup workbook and copy your data into its sheets.");

        var sheets = new List<InitialSheet>();
        foreach (var type in order.Where(tabs.Contains))
        {
            stream.Position = 0;
            var (rows, headers) = await ReadXlsx(stream, type, ct, allowEmpty: true);
            var expected = FleetCommercialQueryHandlers.InitialSetupHeaders(type).Select(NormalizeHeader).ToArray();
            if (!headers.ToHashSet(StringComparer.Ordinal).SetEquals(expected))
                throw new ValidationException($"Keep all column headings on the {type} sheet from the exported setup template.");
            if (rows.Count > 0) sheets.Add(new(type, headers, rows));
        }
        var count = sheets.Sum(x => x.Rows.Count);
        if (count is 0 or > 5000)
            throw new ValidationException("Enter between one and 5,000 data rows across the setup workbook.");
        return sheets.ToArray();
    }
}
