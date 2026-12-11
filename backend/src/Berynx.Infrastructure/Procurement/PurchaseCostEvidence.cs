using System.Text.Json;
using Berynx.Domain.Accounting;
using Berynx.Domain.Procurement;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Procurement;

internal sealed record PurchaseRateEvidence
{
    public Guid InvoiceId { get; init; }
    public Guid InvoiceLineId { get; init; }
    public Guid VoucherId { get; init; }
    public DateOnly InvoiceDate { get; init; }
    public DateTimeOffset PostedAt { get; init; }
    public Guid ProductId { get; init; }
    public Guid SupplierId { get; init; }
    public string Unit { get; init; } = "";
    public decimal Rate { get; init; }
}

internal sealed record OrderMaterialCost(Guid OrderLineId, decimal Quantity, PurchaseRateEvidence? Source)
{
    public decimal? Amount => Source is null ? null : PurchaseCostEvidence.ValueFor(Source.Rate, Quantity);
}

internal sealed record ConfirmedPurchaseCosts(DateTimeOffset CapturedAt, decimal SalesNetOfGst,
    OrderMaterialCost[] Lines)
{
    public decimal? EstimatedMaterialCost => Lines.Length > 0 && Lines.All(x => x.Amount.HasValue)
        ? Lines.Sum(x => x.Amount!.Value) : null;
}

internal static class PurchaseCostEvidence
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static decimal? ValueFor(decimal rate, decimal quantity) =>
        quantity <= 0 || rate <= 0 || rate > 9999999999999999m / quantity
            ? null : decimal.Round(rate * quantity, 2, MidpointRounding.AwayFromZero);

    internal static IQueryable<PurchaseRateEvidence> RecentRates(BerynxDbContext db, Guid branchId, DateTimeOffset asOf) =>
        from invoice in db.Set<M07SupplierInvoice>().AsNoTracking()
        join line in db.Set<M07SupplierInvoiceLine>() on new { invoice.TenantId, invoice.SupplierInvoiceId }
            equals new { line.TenantId, line.SupplierInvoiceId }
        join order in db.Set<M07PurchaseOrder>() on new { invoice.TenantId, invoice.PurchaseOrderId }
            equals new { order.TenantId, PurchaseOrderId = (Guid?)order.PurchaseOrderId }
        join voucher in db.Set<M12Voucher>() on new { invoice.TenantId, VoucherId = invoice.JournalId }
            equals new { voucher.TenantId, VoucherId = (Guid?)voucher.VoucherId }
        where order.BranchId == branchId && invoice.PostedAt != null && invoice.PostedAt <= asOf &&
            invoice.InvoiceDate <= DateOnly.FromDateTime(asOf.UtcDateTime) &&
            invoice.SubmissionFingerprint != null && line.GoodsReceiptLineId != null &&
            (invoice.Status == "Posted" || invoice.Status == "Part-paid" || invoice.Status == "Paid") &&
            voucher.SourceModule == "M07" && voucher.SourceEntityId == invoice.SupplierInvoiceId &&
            voucher.Status == "Posted" && voucher.ReversalOfVoucherId == null
        orderby invoice.InvoiceDate descending, invoice.PostedAt descending, line.InvoiceLineId
        select new PurchaseRateEvidence
        {
            InvoiceId = invoice.SupplierInvoiceId, InvoiceLineId = line.InvoiceLineId, VoucherId = voucher.VoucherId,
            InvoiceDate = invoice.InvoiceDate, PostedAt = invoice.PostedAt!.Value, ProductId = line.ProductId, SupplierId = invoice.SupplierPartyId,
            Unit = line.UnitCode, Rate = line.Rate
        };
}
