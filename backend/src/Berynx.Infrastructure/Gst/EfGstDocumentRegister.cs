using Berynx.Application.Gst;
using Berynx.Domain.Gst.Policies;
using Berynx.Domain.Invoicing;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Gst;

public sealed partial class EfGstReadStore
{
    public async Task<GstDocumentRegisterPage> GetDocumentRegister(
        Guid userId, GstDocumentRegisterFilter filter, int page, CancellationToken ct)
    {
        var asOf = DateTimeOffset.UtcNow;
        var scopes = await access.Scopes(userId, "m13.gst.view", ct);
        var exportScopes = await access.Scopes(userId, "m13.gst.export", ct);
        var query = DocumentRegisterSources(db, filter, asOf, scopes);
        const int pageSize = 25;
        var total = await query.CountAsync(ct);
        page = Math.Clamp(page, 1, total == 0 ? 1 : (total - 1) / pageSize + 1);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        return new(rows, total, page, pageSize, asOf, IntersectBranchScopes(scopes, exportScopes).Count > 0);
    }

    public async Task<GstDocumentRegisterExport> ExportDocumentRegister(
        Guid userId, GstDocumentRegisterFilter filter, int maxRows, CancellationToken ct)
    {
        var asOf = DateTimeOffset.UtcNow;
        var view = await access.Scopes(userId, "m13.gst.view", ct);
        var export = await access.Scopes(userId, "m13.gst.export", ct);
        var rows = await DocumentRegisterSources(db, filter, asOf, IntersectBranchScopes(view, export))
            .Take(maxRows).ToArrayAsync(ct);
        return new(rows, asOf);
    }

    internal static IQueryable<GstDocumentRegisterRow> DocumentRegisterSources(BerynxDbContext db,
        GstDocumentRegisterFilter filter, DateTimeOffset asOf,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes) =>
        FilterDocumentRegister(ApplyBranchScope(db.Set<M10Invoice>().AsNoTracking(), scopes), filter, asOf);

    internal static IQueryable<GstDocumentRegisterRow> FilterDocumentRegister(IQueryable<M10Invoice> invoices,
        GstDocumentRegisterFilter filter, DateTimeOffset asOf)
    {
        var end = GstFilingPolicy.MonthEnd(filter.PeriodStart);
        var rows = invoices.Where(x => x.InvoiceDate >= filter.PeriodStart && x.InvoiceDate <= end &&
            (x.Status == "Posted" || x.Status == "Cancelled" && x.PostedAt != null)).Select(x => new GstDocumentRegisterRow
        {
            InvoiceId = x.InvoiceId, BranchId = x.BranchId, InvoiceDate = x.InvoiceDate, Number = x.Number,
            CustomerName = x.CustomerNameSnapshot, InvoiceStatus = x.Status, RecordedEInvoiceStatus = x.EInvoiceStatus,
            Irn = x.Irn, AckNumber = x.AckNumber, AckAt = x.AckAt, IrnCancelledAt = x.IrnCancelledAt,
            IrnStatus = x.IrnCancelledAt != null || x.EInvoiceStatus == "Cancelled" ? "cancelled"
                : !string.IsNullOrWhiteSpace(x.Irn) ? "recorded"
                : x.EInvoiceStatus == "Required" ? "required-missing" : "not-recorded",
            EwayBillNumber = x.EwayBillNumber, EwayBillValidUntil = x.EwayBillValidUntil,
            EwayStatus = string.IsNullOrWhiteSpace(x.EwayBillNumber) ? "not-recorded"
                : x.EwayBillValidUntil == null ? "validity-not-recorded"
                : x.EwayBillValidUntil <= asOf ? "validity-ended" : "validity-current",
        });
        if (filter.IrnStatus is not null) rows = rows.Where(x => x.IrnStatus == filter.IrnStatus);
        if (filter.EwayStatus is not null) rows = rows.Where(x => x.EwayStatus == filter.EwayStatus);
        return filter.EwayStatus == "validity-current"
            ? rows.OrderBy(x => x.EwayBillValidUntil).ThenBy(x => x.InvoiceId)
            : rows.OrderByDescending(x => x.InvoiceDate).ThenBy(x => x.Number).ThenBy(x => x.InvoiceId);
    }
}
