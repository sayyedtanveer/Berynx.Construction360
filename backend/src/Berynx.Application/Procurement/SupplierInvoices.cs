using Berynx.Application.Common;

namespace Berynx.Application.Procurement;

public sealed record M07SupplierInvoiceSubmission(
    Guid SubmissionId, string SupplierInvoiceNumber, DateOnly InvoiceDate, DateOnly DueDate,
    string PlaceOfSupplyStateCode, decimal DocumentTotal, string? VarianceReason,
    M07SupplierInvoiceMatch[] Lines, bool ForwardChargeConfirmed);

public sealed record M07SupplierInvoiceMatch(
    Guid GoodsReceiptLineId, decimal Quantity, decimal Rate, decimal Cgst, decimal Sgst,
    decimal Igst, bool? ItcEligible);
public sealed record M07SupplierInvoiceReversal(long Version, DateOnly ReversalDate, string Reason);

public interface IM07SupplierInvoices
{
    public const string Permission = "m07.supplier_invoices.post";
    public const string ReversePermission = "m07.supplier_invoices.reverse";
    Task<ApplicationResult> Options(Guid actorId, Guid purchaseOrderId, CancellationToken ct);
    Task<ApplicationResult> Submit(Guid actorId, Guid tenantId, Guid purchaseOrderId,
        M07SupplierInvoiceSubmission request, CancellationToken ct);
    Task<ApplicationResult> Resume(Guid actorId, Guid tenantId, Guid purchaseOrderId,
        Guid supplierInvoiceId, CancellationToken ct);
    Task<ApplicationResult> Reverse(Guid actorId, Guid tenantId, Guid purchaseOrderId, Guid supplierInvoiceId,
        M07SupplierInvoiceReversal request, CancellationToken ct);
}
