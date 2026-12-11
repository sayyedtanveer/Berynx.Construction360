using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Xml;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Masters;

public sealed partial class EfMastersWriteStore
{
    private const string PaymentTermEditImport = "payment-term-edits";
    private sealed record PaymentTermEditReference(Guid PaymentTermId, long Version);
    private sealed record PaymentTermEditValues(string Name, int DueDays);

    public async Task<string[][]> ExportPaymentTermEdits(M02User user, string? search, CancellationToken ct)
    {
        var terms = db.Set<M03PaymentTerm>().AsNoTracking().Where(term => term.IsActive);
        var filter = search?.Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(filter))
            terms = terms.Where(term => term.Name.ToLower().Contains(filter));
        var records = await terms.OrderBy(term => term.Name).Take(5001)
            .Select(term => new { term.PaymentTermId, term.Version, term.Name, term.DueDays }).ToArrayAsync(ct);
        if (records.Length > 5000)
            throw new ValidationException("Filter payment terms by name to export up to 5,000 records.");

        var protector = PaymentTermEditProtector(user);
        var rows = records.Select(term => new[] { term.Name, term.DueDays.ToString(CultureInfo.InvariantCulture),
            protector.Protect(JsonSerializer.Serialize(new PaymentTermEditReference(term.PaymentTermId, term.Version))) })
            .ToArray();
        masters.Audit(user, "Export", "M03PaymentTerm", Guid.Empty, null, new { format = "PaymentTermEditWorkbook", count = rows.Length });
        await db.SaveChangesAsync(ct);
        return rows;
    }

    private IDataProtector PaymentTermEditProtector(M02User user) =>
        dataProtection.CreateProtector("M03.PaymentTermEditWorkbook.v1", user.TenantId.ToString("D"));

    private async Task<(M03PaymentTerm Term, PaymentTermEditValues Edit)> ResolvePaymentTermEdit(
        M02User user, Dictionary<string, string> values, CancellationToken ct)
    {
        var token = ImportValue(values, "rowreference");
        if (token.Length is 0 or > 1000)
            throw new ValidationException("Keep the exported payment term row reference.");
        PaymentTermEditReference? reference;
        try
        {
            reference = JsonSerializer.Deserialize<PaymentTermEditReference>(PaymentTermEditProtector(user).Unprotect(token));
        }
        catch (Exception failure) when (failure is CryptographicException or JsonException)
        {
            throw new ValidationException("The row reference is invalid for this company. Export the payment terms again.");
        }

        var requested = ReadPaymentTerm(values);
        try
        {
            XmlConvert.VerifyXmlChars(requested.Name);
        }
        catch (XmlException)
        {
            throw new ValidationException("The payment term name contains a character that Excel cannot store.");
        }
        var term = reference is null ? null : await db.Set<M03PaymentTerm>().SingleOrDefaultAsync(row =>
            row.IsActive && row.PaymentTermId == reference.PaymentTermId, ct);
        if (term is null || term.Version != reference!.Version)
            throw new ValidationException("The payment term changed after export. Export the payment terms again.");
        if (term.Name != requested.Name)
            await RequireAvailablePaymentTermName(term.PaymentTermId, requested.Name, ct);
        return (term, new PaymentTermEditValues(requested.Name, requested.DueDays));
    }

    private async Task RequireAvailablePaymentTermName(Guid termId, string name, CancellationToken ct)
    {
        var normalized = name.ToLowerInvariant();
        if (await db.Set<M03PaymentTerm>().AnyAsync(row => row.PaymentTermId != termId && row.Name.ToLower() == normalized, ct))
            throw new ValidationException("Another payment term already uses this name.");
    }

    private async Task ApplyPaymentTermEdit(M02User user, Dictionary<string, string> values,
        List<ImportUndoItem> undo, CancellationToken ct)
    {
        var (term, edit) = await ResolvePaymentTermEdit(user, values, ct);
        var before = new PaymentTermEditValues(term.Name, term.DueDays);
        if (before == edit) return;

        term.Name = edit.Name;
        term.DueDays = edit.DueDays;
        term.Version++;
        undo.Add(new ImportUndoItem("payment-term-edit", term.PaymentTermId, false, term.Version, JsonSerializer.Serialize(before)));
        masters.Audit(user, "ImportUpdate", "M03PaymentTerm", term.PaymentTermId, before, edit);
    }

    private async Task UndoPaymentTermEdit(M02User user, ImportUndoItem item, CancellationToken ct)
    {
        var term = await db.Set<M03PaymentTerm>().SingleOrDefaultAsync(x => x.PaymentTermId == item.Id && x.IsActive, ct)
            ?? throw new ValidationException("An edited payment term is no longer available.");
        if (term.Version != item.ExpectedVersion) throw new DbUpdateConcurrencyException();
        var original = JsonSerializer.Deserialize<PaymentTermEditValues>(item.BeforeJson!)
            ?? throw new ValidationException("The imported payment term undo snapshot is invalid.");
        if (term.Name != original.Name)
            await RequireAvailablePaymentTermName(term.PaymentTermId, original.Name, ct);
        var before = new PaymentTermEditValues(term.Name, term.DueDays);
        term.Name = original.Name;
        term.DueDays = original.DueDays;
        term.Version++;
        masters.Audit(user, "UndoImport", "M03PaymentTerm", term.PaymentTermId, before, original);
    }
}
