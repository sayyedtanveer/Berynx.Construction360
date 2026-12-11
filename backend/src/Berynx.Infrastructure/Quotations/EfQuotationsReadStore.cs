using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Quotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Quotations;
using Berynx.Domain.Quotations.Policies;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Quotations;

public sealed class EfQuotationsReadStore(
    BerynxDbContext db,
    ITenantModuleAccess access,
    ITenantEntitlementService entitlements) : IQuotationsReadStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<object> ListQuotations(
        Guid userId, string? q, string? status, Guid? customerId, Guid? ownerId, Guid? branchId,
        int page, int pageSize, CancellationToken ct)
    {
        var scopes = await access.Scopes(userId, "m05.quotations.view", ct);
        var query = db.Set<M05Quotation>().AsNoTracking().Where(x => x.IsActiveRevision);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x =>
                (own && x.SalespersonUserId == userId) ||
                (x.BranchId != null && branches.Contains(x.BranchId.Value)));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var search = q.Trim();
            query = query.Where(x => (x.Number ?? "").Contains(search) ||
                                     x.CustomerNameSnapshot.Contains(search));
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        if (customerId is not null) query = query.Where(x => x.CustomerPartyId == customerId);
        if (ownerId is not null) query = query.Where(x => x.SalespersonUserId == ownerId);
        if (branchId is not null) query = query.Where(x => x.BranchId == branchId);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize == 0 ? 25 : pageSize, 1, 100);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.UpdatedAt).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => new
            {
                x.QuotationId, x.SeriesId, x.RevisionNumber, x.Number, x.CustomerPartyId,
                x.CustomerNameSnapshot, x.SiteId, x.BranchId, x.SalespersonUserId, x.Status,
                x.PriceBasis, x.ValidUntil, x.Total, x.Version, x.CreatedAt, x.UpdatedAt
            }).ToListAsync(ct);
        return new { page, pageSize, total, rows };
    }

    public async Task<ApplicationResult> GetQuotationDetail(Guid userId, Guid quotationId, CancellationToken ct)
    {
        var quotation = await db.Set<M05Quotation>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quotation is null || !await CanView(userId, quotation, ct))
            return ApplicationResult.NotFound();
        var lines = await db.Set<M05QuotationLine>().AsNoTracking()
            .Where(x => x.QuotationId == quotationId).ToListAsync(ct);
        var consumed = await db.Set<M06QuotationAllocation>().AsNoTracking()
            .Where(x => x.QuotationId == quotationId)
            .GroupBy(x => x.QuotationLineId)
            .Select(x => new { LineId = x.Key, Quantity = x.Sum(row => row.Quantity) })
            .ToDictionaryAsync(x => x.LineId, x => x.Quantity, ct);
        var createdOrders = await db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => x.SourceQuotationId == quotationId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new { x.SalesOrderId, x.Number, x.Status, x.CreatedAt, x.Total })
            .ToListAsync(ct);
        var charges = await db.Set<M05QuotationCharge>().AsNoTracking()
            .Where(x => x.QuotationId == quotationId).ToListAsync(ct);
        var activities = await db.Set<M05QuotationActivity>().AsNoTracking()
            .Where(x => x.QuotationId == quotationId).OrderByDescending(x => x.At).Take(200).ToListAsync(ct);
        var approval = quotation.ApprovalRequestId is { } approvalId
            ? await db.Set<M02ApprovalRequest>().AsNoTracking().SingleOrDefaultAsync(x => x.RequestId == approvalId, ct)
            : null;
        var canViewCost = await access.CanAccess("M03", userId, "global.view_cost",
            quotation.BranchId, null, quotation.SalespersonUserId, ct, write: false);
        var canShare = quotation.Status == "Sent" && quotation.ContactId.HasValue &&
            quotation.ValidUntil >= DateOnly.FromDateTime(DateTime.UtcNow) &&
            await access.CanAccess("M05", userId, "m05.quotations.issue", quotation.BranchId,
                null, quotation.SalespersonUserId, ct);
        return ApplicationResult.Ok(new
        {
            quotation.QuotationId, quotation.SeriesId, quotation.RevisionNumber, quotation.Number,
            quotation.SourceEnquiryId, quotation.CustomerPartyId, quotation.CustomerNameSnapshot,
            quotation.CustomerGstinSnapshot, quotation.CustomerAddressSnapshot, quotation.SiteId,
            quotation.SiteAddressSnapshot, quotation.BranchId, quotation.SalespersonUserId,
            quotation.Status, quotation.PriceBasis, quotation.ValidUntil, quotation.PaymentTermId,
            quotation.PlaceOfSupplyStateCode, quotation.DeliveryTerms, quotation.TermsAndConditions,
            quotation.InternalNotes, quotation.Subtotal, quotation.DiscountTotal, quotation.ChargesTotal,
            quotation.TaxTotal, quotation.Total, quotation.CostStatus,
            MarginPercent = canViewCost ? quotation.MarginPercent : null,
            RateComparison = canViewCost ? quotation.RateComparisonJson : null,
            quotation.ApprovalSnapshotJson, approvalStatus = approval?.Status,
            quotation.ApprovalRequestId, quotation.Version, quotation.CreatedAt, quotation.UpdatedAt,
            quotation.IssuedAt, quotation.AcceptedAt, quotation.RejectedAt, canShare,
            Lines = lines.Select(line => new
            {
                line.LineId, line.QuotationId, line.ProductId, line.Description,
                line.Quantity, line.UnitCode, line.Rate, line.DiscountPercent,
                line.GstPercent, line.TaxableAmount, line.CgstAmount, line.SgstAmount,
                line.IgstAmount, line.TaxAmount, line.Total, line.PriceListId,
                line.RateSource, line.RmcGrade, line.RmcSlumpBand,
                line.RmcAdmixtureCode, line.RmcPumpType, line.TaxSnapshotJson,
                ConsumedQuantity = consumed.GetValueOrDefault(line.LineId),
                RemainingQuantity = Math.Max(0m, line.Quantity - consumed.GetValueOrDefault(line.LineId))
            }),
            Charges = charges,
            Activities = activities,
            CreatedOrders = createdOrders
        });
    }

    public async Task<object> GetCustomerHistory(
        Guid userId, Guid customerId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.Set<M05Quotation>().AsNoTracking().Where(x =>
            x.CustomerPartyId == customerId && x.IsActiveRevision);
        var scopes = await access.Scopes(userId, "m05.quotations.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x =>
                (own && x.SalespersonUserId == userId) ||
                (x.BranchId != null && branches.Contains(x.BranchId.Value)));
        }
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize == 0 ? 25 : pageSize, 1, 100);
        return await query.OrderByDescending(x => x.CreatedAt).Skip((page - 1) * pageSize)
            .Take(pageSize).Select(x => new
            {
                x.QuotationId, x.Number, x.RevisionNumber, x.Status, x.Total, x.ValidUntil, x.CreatedAt
            }).ToListAsync(ct);
    }

    public async Task<ApplicationResult> GetPrintHtml(Guid userId, Guid quotationId, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var quote = await db.Set<M05Quotation>().AsNoTracking().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quote is null || !await CanView(userId, quote, ct))
            return ApplicationResult.NotFound();
        var lines = await db.Set<M05QuotationLine>().AsNoTracking().Where(x => x.QuotationId == quotationId).ToListAsync(ct);
        var charges = await db.Set<M05QuotationCharge>().AsNoTracking().Where(x => x.QuotationId == quotationId).ToListAsync(ct);
        var e = HtmlEncoder.Default;
        var content = new StringBuilder()
            .Append("<!doctype html><html><head><meta charset=\"utf-8\"><title>")
            .Append(e.Encode($"Quotation {quote.Number ?? "Draft"}")).Append("</title>")
            .Append("<style>body{font:14px Arial;color:#242424;margin:32px}h1{color:#8d4a32}table{width:100%;border-collapse:collapse;margin:20px 0}th,td{border-bottom:1px solid #ddd;padding:8px;text-align:left}.total{text-align:right;font-size:18px;font-weight:bold}@media print{button{display:none}}</style></head><body>")
            .Append("<button onclick=\"window.print()\">Print / Save as PDF</button><h1>")
            .Append(e.Encode(quote.CompanyLegalNameSnapshot)).Append("</h1><h2>Quotation ")
            .Append(e.Encode(quote.Number ?? "Draft")).Append("</h2><p>Customer: ")
            .Append(e.Encode(quote.CustomerNameSnapshot)).Append("<br>Address: ")
            .Append(e.Encode(quote.CustomerAddressSnapshot)).Append("</p><table><thead><tr><th>Item</th><th>Qty</th><th>Rate</th><th>Discount</th><th>Tax</th><th>Total</th></tr></thead><tbody>");
        foreach (var line in lines)
            content.Append("<tr><td>").Append(e.Encode(line.Description)).Append("</td><td>")
                .Append(line.Quantity.ToString("0.###")).Append(' ').Append(e.Encode(line.UnitCode)).Append("</td><td>")
                .Append(line.Rate.ToString("0.0000")).Append("</td><td>").Append(line.DiscountPercent.ToString("0.####"))
                .Append("%</td><td>CGST ").Append(line.CgstAmount.ToString("0.00"))
                .Append(" / SGST ").Append(line.SgstAmount.ToString("0.00"))
                .Append(" / IGST ").Append(line.IgstAmount.ToString("0.00"))
                .Append("</td><td>").Append(line.Total.ToString("0.00")).Append("</td></tr>");
        foreach (var charge in charges)
            content.Append("<tr><td>").Append(e.Encode(charge.Description)).Append(" (charge)</td><td>1</td><td>")
                .Append(charge.Amount.ToString("0.00")).Append("</td><td>—</td><td>CGST ")
                .Append(charge.CgstAmount.ToString("0.00")).Append(" / SGST ")
                .Append(charge.SgstAmount.ToString("0.00")).Append(" / IGST ")
                .Append(charge.IgstAmount.ToString("0.00")).Append("</td><td>")
                .Append(charge.Total.ToString("0.00")).Append("</td></tr>");
        db.Add(new M05QuotationActivity
        {
            TenantId = quote.TenantId,
            ActivityId = Guid.NewGuid(),
            QuotationId = quote.QuotationId,
            ActorUserId = actor.UserId,
            Action = "Printed",
            DetailJson = JsonSerializer.Serialize(new { quote.Number, quote.RevisionNumber }, Json),
            At = DateTimeOffset.UtcNow
        });
        db.Add(new M02AuditEvent
        {
            TenantId = quote.TenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actor.UserId,
            ActorSubject = actor.ProviderSubject ?? actor.UserId.ToString(),
            Action = "Quotation printed",
            EntityType = "M05Quotation",
            EntityId = quote.QuotationId,
            Before = "{}",
            After = JsonSerializer.Serialize(new { quote.Number, quote.RevisionNumber }, Json),
            At = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
        content.Append("</tbody></table><p>Place of supply: ").Append(e.Encode(quote.PlaceOfSupplyStateCode))
            .Append("<br>Seller GSTIN: ").Append(e.Encode(quote.SellerGstinSnapshot))
            .Append("<br>Customer GSTIN: ").Append(e.Encode(quote.CustomerGstinSnapshot ?? "Not provided"))
            .Append("<br>Site: ").Append(e.Encode(quote.SiteAddressSnapshot))
            .Append("</p><p>Delivery: ").Append(e.Encode(quote.DeliveryTerms))
            .Append("</p><p>Terms: ").Append(e.Encode(quote.TermsAndConditions))
            .Append("</p><div class=\"total\">Total: ").Append(quote.Total.ToString("0.00"))
            .Append("</div><p>Valid until: ").Append(quote.ValidUntil.ToString("yyyy-MM-dd"))
            .Append("</p></body></html>");
        return ApplicationResult.Ok(content.ToString());
    }

    public async Task<ApplicationResult> GetPublicQuotation(string token, CancellationToken ct)
    {
        var hash = QuotationPolicy.HashToken(token);
        var link = await db.Set<M05QuotationLink>().IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null, ct);
        if (link is null || link.ExpiresAt <= DateTimeOffset.UtcNow) return ApplicationResult.NotFound();
        await entitlements.RequirePublicModule(link.TenantId, "M05", cancellationToken: ct);
        var quote = await db.Set<M05Quotation>().IgnoreQueryFilters().AsNoTracking()
            .SingleOrDefaultAsync(x => x.TenantId == link.TenantId && x.QuotationId == link.QuotationId, ct);
        if (quote is null || quote.Status is not ("Sent" or "Accepted" or "Rejected"))
            return ApplicationResult.NotFound();
        var lines = await db.Set<M05QuotationLine>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == link.TenantId && x.QuotationId == quote.QuotationId)
            .Select(x => new
            {
                x.Description, x.Quantity, x.UnitCode, x.Rate, x.DiscountPercent, x.GstPercent,
                x.CgstAmount, x.SgstAmount, x.IgstAmount, x.TaxAmount, x.Total
            })
            .ToListAsync(ct);
        var charges = await db.Set<M05QuotationCharge>().IgnoreQueryFilters().AsNoTracking()
            .Where(x => x.TenantId == link.TenantId && x.QuotationId == quote.QuotationId)
            .Select(x => new
            {
                x.Description, x.Amount, x.TaxRatePercent, x.CgstAmount, x.SgstAmount,
                x.IgstAmount, x.TaxAmount, x.Total
            })
            .ToListAsync(ct);
        return ApplicationResult.Ok(new
        {
            quote.Number, quote.RevisionNumber, quote.CompanyLegalNameSnapshot,
            quote.CustomerNameSnapshot, quote.CustomerAddressSnapshot, quote.SiteAddressSnapshot,
            quote.PriceBasis, quote.ValidUntil, quote.DeliveryTerms, quote.TermsAndConditions,
            quote.Subtotal, quote.DiscountTotal, quote.ChargesTotal, quote.TaxTotal, quote.Total,
            Status = quote.ValidUntil < DateOnly.FromDateTime(DateTime.UtcNow) ? "Expired" : quote.Status,
            lines, charges
        });
    }

    private async Task<bool> CanView(Guid userId, M05Quotation quote, CancellationToken ct) =>
        await access.CanAccess("M05", userId, "m05.quotations.view",
            quote.BranchId, null, quote.SalespersonUserId, ct, write: false);
}
