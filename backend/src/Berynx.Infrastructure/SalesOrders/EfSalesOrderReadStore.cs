using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Berynx.Application.SalesOrders;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.SalesOrders;

public sealed class EfSalesOrderReadStore(BerynxDbContext db) : ISalesOrderReadStore
{
    public async Task<object> GetDeliveryTolerancesAsync(CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(ct);
        var setup = TenantSetupJson.Decode(tenant);
        return new
        {
            version = tenant.Version,
            rmcPercent = setup.M06RmcOverdeliveryTolerancePercent,
            steelPercent = setup.M06SteelOverdeliveryTolerancePercent
        };
    }

    public async Task<object> ListOrdersAsync(
        Guid actorUserId, string? q, string? status, Guid? customerId, Guid? siteId,
        Guid? productId, Guid? branchId, DateOnly? from, DateOnly? to,
        int page, int pageSize, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M06SalesOrder>().AsNoTracking();
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId != null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId != null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x => (own && x.SalesOwnerUserId == actorUserId) ||
                                     (x.BranchId != null && branches.Contains(x.BranchId.Value)) ||
                                     (plants.Length > 0 && db.Set<M06DeliverySchedule>().Any(schedule =>
                                         schedule.SalesOrderId == x.SalesOrderId &&
                                         schedule.PreferredPlantId != null &&
                                         plants.Contains(schedule.PreferredPlantId.Value))));
        }
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(x => x.Number.Contains(term) ||
                                     x.CustomerNameSnapshot.Contains(term) ||
                                     (x.CustomerPoNumber ?? "").Contains(term));
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        if (customerId.HasValue) query = query.Where(x => x.CustomerPartyId == customerId);
        if (siteId.HasValue) query = query.Where(x => x.SiteId == siteId);
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId);
        if (from.HasValue) query = query.Where(x => x.OrderDate >= from);
        if (to.HasValue) query = query.Where(x => x.OrderDate <= to);
        if (productId.HasValue)
            query = query.Where(x => db.Set<M06SalesOrderLine>().Any(line =>
                line.SalesOrderId == x.SalesOrderId && line.ProductId == productId));

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize == 0 ? 25 : pageSize, 1, 100);
        var total = await query.LongCountAsync(ct);
        var rows = await query.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.SalesOrderId, x.Number, x.OrderDate, x.CustomerPartyId,
                x.CustomerNameSnapshot, x.SiteId, x.SourceQuotationId,
                x.SourceQuotationNumber, x.OrderType, x.Status, x.Total,
                x.BranchId, x.SalesOwnerUserId, x.Version, x.UpdatedAt
            }).ToListAsync(ct);
        return new { page, pageSize, total, rows };
    }

    public async Task<SalesOrderScopeContext?> GetOrderScopeContextAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId)
            .Select(x => new { x.BranchId, x.SalesOwnerUserId })
            .SingleOrDefaultAsync(ct);
        if (order is null) return null;

        var plantIds = await db.Set<M06DeliverySchedule>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId && x.PreferredPlantId != null)
            .Select(x => x.PreferredPlantId!.Value)
            .Distinct()
            .ToArrayAsync(ct);

        return new SalesOrderScopeContext(order.BranchId, order.SalesOwnerUserId, plantIds);
    }

    public async Task<object?> GetOrderDetailAsync(Guid orderId, bool canViewCost, CancellationToken ct)
    {
        var order = await db.Set<M06SalesOrder>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.SalesOrderId == orderId, ct);
        if (order is null) return null;

        var lines = await db.Set<M06SalesOrderLine>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).OrderBy(x => x.ProductNameSnapshot).ToListAsync(ct);
        var charges = await db.Set<M06SalesOrderCharge>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).ToListAsync(ct);
        var schedules = await db.Set<M06DeliverySchedule>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).OrderBy(x => x.DeliveryDate).ToListAsync(ct);
        var scheduleApprovalIds = schedules.Where(x => x.ApprovalRequestId != null)
            .Select(x => x.ApprovalRequestId!.Value).ToArray();
        var scheduleApprovalStatuses = await db.Set<M02ApprovalRequest>().AsNoTracking()
            .Where(x => scheduleApprovalIds.Contains(x.RequestId))
            .ToDictionaryAsync(x => x.RequestId, x => x.Status, ct);
        var documents = await db.Set<M06LinkedDocument>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).OrderBy(x => x.LinkedAt).ToListAsync(ct);
        var activities = await db.Set<M06Activity>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).OrderByDescending(x => x.At).Take(200).ToListAsync(ct);
        var amendments = await db.Set<M06Amendment>().AsNoTracking()
            .Where(x => x.SalesOrderId == orderId).OrderByDescending(x => x.RevisionNumber).ToListAsync(ct);
        var amendmentApprovalIds = amendments.Where(x => x.ApprovalRequestId != null)
            .Select(x => x.ApprovalRequestId!.Value).ToArray();
        var amendmentApprovalStatuses = await db.Set<M02ApprovalRequest>().AsNoTracking()
            .Where(x => amendmentApprovalIds.Contains(x.RequestId))
            .ToDictionaryAsync(x => x.RequestId, x => x.Status, ct);

        var unitCodes = lines.Select(x => x.UnitCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var oneUnit = unitCodes.Length == 1;

        return new
        {
            order.SalesOrderId, order.Number, order.OrderDate, order.BranchId,
            order.CustomerPartyId, order.CustomerNameSnapshot, order.SiteId,
            order.SiteAddressSnapshot, order.CustomerPoNumber, order.CustomerPoDate,
            order.CustomerPoAttachmentReference, order.SourceQuotationId,
            order.SourceQuotationNumber, order.OrderType, order.Status,
            order.SalesOwnerUserId, order.RateValidityUntil, order.PaymentTermId,
            order.PaymentTermsSnapshot, order.DeliveryTermsSnapshot, order.Notes,
            order.Subtotal, order.DiscountTotal, order.ChargesTotal, order.TaxTotal, order.Total,
            order.CreditStatus, CreditSnapshot = ParseJson(order.CreditSnapshotJson),
            order.CostStatus,
            EstimatedMarginPercent = canViewCost ? order.EstimatedMarginPercent : null,
            ApprovalSnapshot = ParseJson(order.ApprovalSnapshotJson), order.ApprovalRequestId,
            order.Version, order.ConfirmedAt, order.CompletedAt, order.ClosureReason,
            lines, charges,
            schedules = schedules.Select(x => new
            {
                x.ScheduleId, x.SalesOrderId, x.SalesOrderLineId, x.ProductId, x.Quantity,
                x.DeliveryDate, x.TimeWindow, x.SiteId, x.PreferredPlantId,
                x.OperationalNotes, x.Status, x.ApprovalRequestId, x.CreatedAt,
                approvalStatus = x.ApprovalRequestId is { } id
                    ? scheduleApprovalStatuses.GetValueOrDefault(id) : null
            }),
            amendments = amendments.Select(x => new
            {
                x.AmendmentId, x.SalesOrderId, x.RevisionNumber, x.Reason,
                x.BeforeSnapshotJson, x.ProposedSnapshotJson,
                x.Status, x.ApprovalRequestId, x.RequestedByUserId, x.CreatedAt,
                approvalStatus = x.ApprovalRequestId is { } id
                    ? amendmentApprovalStatuses.GetValueOrDefault(id) : null
            }),
            activities, documents,
            linkedQuotation = order.SourceQuotationId is null
                ? new { status = "not-applicable", message = "No source quotation." }
                : new { status = "available", message = order.SourceQuotationNumber ?? order.SourceQuotationId.Value.ToString() },
            purchaseOrders = ModulePending(documents, "M07", "PurchaseOrder"),
            dispatches = ModulePending(documents, "M08", "Dispatch"),
            invoices = ModulePending(documents, "M10", "Invoice"),
            receipts = ModulePending(documents, "M11", "Receipt"),
            fulfilment = new
            {
                orderedQuantity = oneUnit ? lines.Sum(x => x.OrderedQuantity) : (decimal?)null,
                scheduledQuantity = oneUnit
                    ? schedules.Where(x => x.Status == "Planned" || x.Status == "Released")
                        .Sum(x => x.Quantity)
                    : (decimal?)null,
                quantityUnitCode = oneUnit ? unitCodes[0] : null,
                mixedUnits = !oneUnit,
                lineProgress = lines.Select(line => new
                {
                    line.LineId, line.ProductNameSnapshot, line.UnitCode,
                    line.OrderedQuantity,
                    scheduledQuantity = schedules.Where(x => x.SalesOrderLineId == line.LineId &&
                        x.Status is "Planned" or "Released").Sum(x => x.Quantity),
                    deliveredQuantity = (decimal?)null,
                    invoicedQuantity = (decimal?)null,
                    paidAmount = (decimal?)null
                }),
                deliveredQuantity = (decimal?)null,
                invoicedQuantity = (decimal?)null,
                paidAmount = (decimal?)null,
                downstreamState = "Pending modules M08, M10 and M11"
            }
        };
    }

    public async Task<string?> GetConfirmationHtmlAsync(Guid orderId, CancellationToken ct)
    {
        var order = await db.Set<M06SalesOrder>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.SalesOrderId == orderId, ct);
        if (order is null) return null;

        static string H(string? value) => HtmlEncoder.Default.Encode(value ?? "");
        return $"""
            <!doctype html><html lang="en"><meta charset="utf-8"><title>Sales order {H(order.Number)}</title>
            <body><main><h1>Sales Order {H(order.Number)}</h1>
            <p>Status: {H(order.Status)} · Date: {order.OrderDate:yyyy-MM-dd}</p>
            <p>Customer: {H(order.CustomerNameSnapshot)}</p>
            <p>Customer PO: {H(order.CustomerPoNumber)}</p>
            <p>Site: {H(order.SiteAddressSnapshot)}</p>
            <p>Source quotation: {H(order.SourceQuotationNumber)}</p>
            <p>Payment terms: {H(order.PaymentTermsSnapshot)}</p>
            <p>Delivery terms: {H(order.DeliveryTermsSnapshot)}</p>
            <p>Total: INR {order.Total.ToString("N2", CultureInfo.InvariantCulture)}</p>
            <p>This confirmation uses the stored order snapshot. It is not a digitally signed document.</p>
            </main></body></html>
            """;
    }

    public async Task<PendingOrdersReportOutput> GetPendingOrdersReportAsync(
        Guid actorUserId, Guid? customerId, Guid? siteId, Guid? productId, Guid? branchId,
        bool exportCsv, bool canViewCost, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct)
    {
        var query = db.Set<M06SalesOrder>().AsNoTracking()
            .Where(x => (x.Status == "Confirmed" || x.Status == "In fulfilment" || x.Status == "On hold"));
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branches = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId != null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var plants = scopes.Where(x => x.ScopeType == "Plant" && x.ScopeId != null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x => own && x.SalesOwnerUserId == actorUserId ||
                                     x.BranchId != null && branches.Contains(x.BranchId.Value) ||
                                     plants.Length > 0 && db.Set<M06DeliverySchedule>().Any(schedule =>
                                         schedule.SalesOrderId == x.SalesOrderId &&
                                         schedule.PreferredPlantId != null &&
                                         plants.Contains(schedule.PreferredPlantId.Value)));
        }
        if (customerId.HasValue) query = query.Where(x => x.CustomerPartyId == customerId);
        if (siteId.HasValue) query = query.Where(x => x.SiteId == siteId);
        if (branchId.HasValue) query = query.Where(x => x.BranchId == branchId);
        var orders = await query.OrderBy(x => x.OrderDate).ToListAsync(ct);
        var lineQuery = db.Set<M06SalesOrderLine>().AsNoTracking()
            .Where(line => orders.Select(x => x.SalesOrderId).Contains(line.SalesOrderId));
        if (productId.HasValue) lineQuery = lineQuery.Where(x => x.ProductId == productId);
        var lines = await lineQuery.ToListAsync(ct);
        var lineIds = lines.Select(x => x.LineId).ToArray();
        var scheduledByLine = await db.Set<M06DeliverySchedule>().AsNoTracking()
            .Where(schedule => lineIds.Contains(schedule.SalesOrderLineId) &&
                (schedule.Status == "Planned" || schedule.Status == "Released"))
            .GroupBy(schedule => schedule.SalesOrderLineId)
            .Select(group => new { LineId = group.Key, Quantity = group.Sum(x => x.Quantity) })
            .ToDictionaryAsync(x => x.LineId, x => x.Quantity, ct);
        var rows = orders.SelectMany(order => lines.Where(line => line.SalesOrderId == order.SalesOrderId)
            .Select(line => new
            {
                order.SalesOrderId, order.Number, order.OrderDate, order.CustomerPartyId,
                order.CustomerNameSnapshot, order.SiteId, line.ProductId,
                line.ProductNameSnapshot, line.UnitCode, line.OrderedQuantity,
                scheduledQuantity = scheduledByLine.GetValueOrDefault(line.LineId),
                pendingQuantity = Math.Max(0m, line.OrderedQuantity - line.DeliveredQuantity),
                pendingValue = line.PendingValue()
            })).ToArray();

        if (exportCsv)
        {
            var csv = new StringBuilder("Order,Date,Customer,Site,Product,Unit,Ordered,Scheduled,Remaining,Value\r\n");
            foreach (var row in rows)
                csv.Append(Csv(row.Number)).Append(',').Append(row.OrderDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
                    .Append(',').Append(Csv(row.CustomerNameSnapshot)).Append(',').Append(row.SiteId?.ToString() ?? "")
                    .Append(',').Append(Csv(row.ProductNameSnapshot)).Append(',').Append(Csv(row.UnitCode))
                    .Append(',').Append(row.OrderedQuantity.ToString(CultureInfo.InvariantCulture))
                    .Append(',').Append(row.scheduledQuantity.ToString(CultureInfo.InvariantCulture))
                    .Append(',').Append(row.pendingQuantity.ToString(CultureInfo.InvariantCulture))
                    .Append(',').Append(row.pendingValue.ToString("0.00", CultureInfo.InvariantCulture)).Append("\r\n");
            return new PendingOrdersReportOutput(true, null, Encoding.UTF8.GetBytes(csv.ToString()));
        }

        return new PendingOrdersReportOutput(false, new
        {
            rows,
            total = rows.Length,
            valueVisibility = canViewCost ? "Cost permission present; only order sales values are included." :
                "Sales values only; cost and margin are hidden.",
            deliveredQuantityState = "Unavailable until M08 is implemented.",
            export = "/api/v1/m06/reports/pending-orders?format=csv"
        }, null);
    }

    private static object ModulePending(IReadOnlyList<M06LinkedDocument> documents, string module, string type)
    {
        var found = documents.Where(x => x.SourceModule == module && x.DocumentType == type).ToArray();
        if (found.Length == 0)
            return new
            {
                state = "unavailable",
                reason = $"{module} is not implemented; no {type} records are available."
            };
        return new { state = "available", reason = (string?)null, documents = found };
    }

    private static JsonElement ParseJson(string value)
    {
        using var document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private static string Csv(string? value) =>
        "\"" + (value ?? "").Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
