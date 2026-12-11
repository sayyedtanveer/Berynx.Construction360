using System.Data;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Gst;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;
using Berynx.Domain.Gst;
using Berynx.Domain.Gst.Policies;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Gst;

public sealed class EfGstWriteStore(BerynxDbContext db, ITenantModuleAccess access) : IGstWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> ReviewException(
        Guid tenantId, Guid actorUserId, M13ExceptionReviewRequest request, CancellationToken ct)
    {
        var periodEnd = GstFilingPolicy.MonthEnd(request.PeriodStart);
        var scopes = await access.Scopes(actorUserId, "m13.exceptions.review", ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var filing = await db.Set<M13GstPeriod>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PeriodStart == request.PeriodStart, ct);
        if (filing?.Status == "Filed")
            return ApplicationResult.Conflict(new { detail = "Filed GST periods are locked; correct source documents in a later period." });
        var vouchers = GstOutwardSources.PeriodVouchers(db, request.PeriodStart, periodEnd, [("All", null)])
            .Where(x => x.SourceEntityId == request.InvoiceId);
        var posting = await GstOutwardSources.InvoicePostings(db, vouchers).FirstOrDefaultAsync(ct);
        if (posting is null)
            return ApplicationResult.NotFound(new { detail = "Invoice is outside the selected GST period." });
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == posting.Voucher.BranchId))
            return ApplicationResult.Forbid();
        var review = await db.Set<M13ExceptionReview>().SingleOrDefaultAsync(x =>
            x.PeriodStart == request.PeriodStart && x.InvoiceId == request.InvoiceId &&
            x.ExceptionCode == request.ExceptionCode, ct);
        if (review is null)
        {
            review = new M13ExceptionReview
            {
                TenantId = tenantId,
                ReviewId = Guid.NewGuid(),
                PeriodStart = request.PeriodStart,
                InvoiceId = request.InvoiceId,
                ExceptionCode = request.ExceptionCode
            };
            db.Add(review);
        }
        review.ReviewNote = request.ReviewNote.Trim();
        review.ReviewedByUserId = actorUserId;
        review.ReviewedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Ok(new { review.ReviewId, review.ReviewedAt });
    }

    public async Task<ApplicationResult> MarkFiled(
        Guid tenantId, Guid actorUserId, M13MarkFiledRequest request, CancellationToken ct)
    {
        var scopes = await access.Scopes(actorUserId, "m13.periods.file", ct);
        if (!scopes.Any(x => x.ScopeType == "All"))
            return ApplicationResult.Forbid();
        var end = GstFilingPolicy.MonthEnd(request.PeriodStart);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var row = await db.Set<M13GstPeriod>().SingleOrDefaultAsync(x => x.TenantId == tenantId &&
            x.PeriodStart == request.PeriodStart, ct);
        if (row?.Status == "Filed")
            return ApplicationResult.Conflict(new { detail = "GST period is already filed." });

        // Read the same voucher period whose writers check the filing row. With serializable
        // transactions on both paths, filing and a concurrent posting cannot each miss the other.
        var voucherCounts = await db.Set<M12Voucher>().AsNoTracking()
            .Where(x => x.TenantId == tenantId && x.Status == "Posted" &&
                x.VoucherDate >= request.PeriodStart && x.VoucherDate <= end)
            .GroupBy(x => new { x.SourceModule, x.VoucherType })
            .Select(group => new { group.Key.SourceModule, group.Key.VoucherType, Count = group.Count() })
            .ToListAsync(ct);
        var gstVoucherCount = voucherCounts.Where(x => M12PostingEngine.IsGstSource(x.SourceModule, x.VoucherType))
            .Sum(x => x.Count);

        var outward = await GstOutwardSources.Read(db, request.PeriodStart, end, [("All", null)], ct);
        if (outward.Exceptions.Length > 0)
            return ApplicationResult.Conflict(new { detail = "Resolve the GST readiness errors before recording this month as filed." });
        if (row is null)
        {
            row = new M13GstPeriod
            {
                TenantId = tenantId,
                PeriodStart = request.PeriodStart,
                PeriodEnd = end
            };
            db.Add(row);
        }
        row.Status = "Filed";
        row.FiledAt = DateTimeOffset.UtcNow;
        row.FiledByUserId = actorUserId;
        row.ExternalAcknowledgement = request.ExternalAcknowledgement?.Trim() ?? "";
        row.FilingSnapshotJson = JsonSerializer.Serialize(new
        {
            invoiceCount = outward.Invoices.Length,
            outwardMovementCount = outward.Movements.Length,
            outwardTax = outward.Totals,
            gstVoucherCount,
            export = "Internal extract; portal filing remains manual"
        }, Json);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Ok(new { row.PeriodStart, row.PeriodEnd, row.Status, row.FiledAt, externalPortalFiling = false });
    }
}
