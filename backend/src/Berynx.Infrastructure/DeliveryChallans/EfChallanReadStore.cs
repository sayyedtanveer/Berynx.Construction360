using System.Net;
using Berynx.Application.DeliveryChallans;
using Berynx.Domain.DeliveryChallans;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.DeliveryChallans;

public sealed class EfChallanReadStore(BerynxDbContext db) : IChallanReadStore
{
    public async Task<object> ListChallansAsync(
        string? status, Guid? branchId, Guid? customerId, DateOnly? from, DateOnly? to,
        int page, int pageSize, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M09DeliveryChallan>().AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);
        if (branchId is { } branch) query = query.Where(x => x.BranchId == branch);
        if (customerId is { } customer) query = query.Where(x => x.CustomerPartyId == customer);
        if (from is { } start) query = query.Where(x => x.ChallanDate >= start);
        if (to is { } end) query = query.Where(x => x.ChallanDate <= end);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            query = query.Where(x => branches.Contains(x.BranchId));
        }

        var total = await query.CountAsync(ct);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await query.OrderByDescending(x => x.ChallanDate).ThenBy(x => x.Number)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.ChallanId, x.Number, x.ChallanDate, x.Status, x.CustomerNameSnapshot,
                x.SiteAddressSnapshot, x.OrderNumberSnapshot, x.ProductNameSnapshot,
                x.DeliveredQuantity, x.DeliveredValueSnapshot, x.EvidenceState,
                ageDays = today.DayNumber - x.ChallanDate.DayNumber
            }).ToListAsync(ct);

        return new
        {
            items = rows,
            total,
            page,
            pageSize,
            groups = rows.GroupBy(x => new { x.CustomerNameSnapshot, x.SiteAddressSnapshot })
                .Select(g => new { g.Key.CustomerNameSnapshot, g.Key.SiteAddressSnapshot, Count = g.Count() })
        };
    }

    public async Task<ChallanDetailReadModel?> GetChallanDetailAsync(Guid challanId, CancellationToken ct)
    {
        var challan = await db.Set<M09DeliveryChallan>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ChallanId == challanId, ct);
        if (challan is null) return null;

        var history = await db.Set<M09ChallanEvent>().AsNoTracking()
            .Where(x => x.ChallanId == challanId).OrderBy(x => x.OccurredAt)
            .Select(x => new { x.EventType, x.DetailJson, x.OccurredAt })
            .ToListAsync(ct);
        var revisions = await db.Set<M09ChallanRevision>().AsNoTracking()
            .Where(x => x.ChallanId == challanId).OrderBy(x => x.RevisionNumber)
            .Select(x => new
            {
                x.RevisionNumber, x.Status, x.Reason, x.OriginalQuantity,
                x.CorrectedQuantity, x.CreatedAt, x.AppliedAt
            }).ToListAsync(ct);

        return new ChallanDetailReadModel(challan.BranchId, new { challan, history, revisions });
    }

    public async Task<ChallanPrintReadModel?> GetChallanPrintAsync(Guid challanId, CancellationToken ct)
    {
        var row = await db.Set<M09DeliveryChallan>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ChallanId == challanId, ct);
        if (row is null) return null;

        var safeCustomer = WebUtility.HtmlEncode(row.CustomerNameSnapshot);
        var safeSite = WebUtility.HtmlEncode(row.SiteAddressSnapshot);
        var safeProduct = WebUtility.HtmlEncode(row.ProductNameSnapshot);
        var safeReceiver = WebUtility.HtmlEncode(row.ReceiverName ?? "");
        var html = $$"""
            <!doctype html><html><head><meta charset="utf-8"><title>Delivery challan {{WebUtility.HtmlEncode(row.Number)}}</title>
            <style>body{font:14px Arial,sans-serif;margin:24px;color:#292723}header{border-bottom:2px solid #a65d3b;padding-bottom:12px}table{width:100%;border-collapse:collapse;margin-top:20px}td,th{border:1px solid #bbb;padding:10px;text-align:left}.copies{margin-top:30px;color:#555}@media print { button { display: none } }</style></head>
            <body><button onclick="window.print()">Print</button><header><h1>Delivery Challan</h1>
            <strong>{{WebUtility.HtmlEncode(row.Number)}}</strong> · {{row.ChallanDate:dd-MMM-yyyy}} · {{WebUtility.HtmlEncode(row.Status)}}</header>
            <p><b>Customer:</b> {{safeCustomer}}<br><b>Delivery site:</b> {{safeSite}}<br>
            <b>Sales order:</b> {{WebUtility.HtmlEncode(row.OrderNumberSnapshot)}} · PO {{WebUtility.HtmlEncode(row.CustomerPoNumberSnapshot ?? "—")}}</p>
            <table><thead><tr><th>Product</th><th>Quantity</th><th>Unit</th><th>Batch slip</th></tr></thead>
            <tbody><tr><td>{{safeProduct}}</td><td>{{row.DeliveredQuantity:0.###}}</td><td>{{WebUtility.HtmlEncode(row.UnitCodeSnapshot)}}</td><td>{{WebUtility.HtmlEncode(row.BatchSlipNumber)}}</td></tr></tbody></table>
            <p>Vehicle {{WebUtility.HtmlEncode(row.VehicleNumberSnapshot)}} · Driver {{WebUtility.HtmlEncode(row.DriverNameSnapshot)}} · Plant {{WebUtility.HtmlEncode(row.PlantNameSnapshot)}}</p>
            <p>Receiver: {{safeReceiver}} · Evidence: {{WebUtility.HtmlEncode(row.EvidenceState)}}</p>
            <p>Signature reference: {{WebUtility.HtmlEncode(row.SignatureReference ?? "—")}} · Photo reference: {{WebUtility.HtmlEncode(row.PhotoReference ?? "—")}}</p>
            <div class="copies">Customer copy · Accounts copy · Driver copy</div></body></html>
            """;

        return new ChallanPrintReadModel(row.BranchId, html);
    }
}
