namespace Berynx.Application.Procurement;

/// <summary>Stable references for M06 purchase requests and M08 receipt handoff.</summary>
public sealed record M07PurchaseSource(
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    Guid SupplierPartyId,
    Guid? SourceSalesOrderId,
    Guid? SiteId,
    IReadOnlyList<M07PurchaseLineSource> Lines);

public sealed record M07PurchaseLineSource(
    Guid PurchaseOrderLineId,
    Guid ProductId,
    string ProductName,
    string UnitCode,
    decimal OrderedQuantity,
    decimal ReceivedQuantity,
    decimal Rate,
    string? LotOrHeatNumber);

public sealed record M07GoodsReceiptSource(
    Guid GoodsReceiptId,
    string GoodsReceiptNumber,
    Guid PurchaseOrderId,
    Guid PurchaseOrderLineId,
    Guid ProductId,
    decimal ReceivedQuantity,
    string? LotOrHeatNumber,
    string? MtcReference);

/// <summary>
/// Posted supplier transactions are inputs to the shared M12 journal engine,
/// not a second payable ledger owned by M07.
/// </summary>
public sealed record M07SupplierInvoicePosting(
    Guid SupplierInvoiceId,
    Guid SupplierPartyId,
    DateOnly InvoiceDate,
    DateOnly DueDate,
    decimal TaxableAmount,
    decimal TaxAmount,
    decimal TotalAmount,
    IReadOnlyList<M07SupplierInvoicePostingLine> Lines,
    string IdempotencyKey);

public sealed record M07SupplierInvoicePostingLine(
    Guid ProductId,
    string HsnCode,
    decimal TaxableAmount,
    decimal TaxAmount,
    bool ItcEligible,
    bool ReverseCharge,
    string TaxSnapshotJson);

public sealed record M07SupplierPaymentPosting(
    Guid SupplierPaymentId,
    Guid SupplierPartyId,
    DateOnly PaymentDate,
    Guid? DepositAccountId,
    decimal GrossAmount,
    decimal TdsAmount,
    decimal BankCharges,
    IReadOnlyList<M07SupplierPaymentAllocationSource> Allocations,
    string IdempotencyKey);

public sealed record M07SupplierPaymentAllocationSource(
    Guid? SupplierInvoiceId,
    decimal Amount);

public sealed record M07PurchaseOrderLineWrite(
    Guid ProductId, Guid? SourceSalesOrderLineId, decimal Quantity, decimal Rate,
    Guid? SupplierOfferId = null, long? SupplierOfferVersion = null, string? SupplierRateOverrideReason = null);

public sealed record M07PurchaseOrderChargeWrite(string Description, decimal Amount, decimal GstPercent);

public sealed record M07PurchaseOrderWrite(
    string IdempotencyKey, Guid BranchId, Guid SupplierPartyId, Guid? SourceSalesOrderId,
    Guid? SiteId, DateOnly OrderDate, DateOnly? ExpectedDate, string PaymentTerms,
    string DeliveryTerms, string? Notes, M07PurchaseOrderLineWrite[] Lines,
    M07PurchaseOrderChargeWrite[] Charges);

public sealed record M07ReceiptToleranceWrite(long Version, decimal SteelPercent, decimal CementPercent);

public sealed record M07VersionWrite(long Version, string? Reason);

public sealed record M07ReceiptLineWrite(
    Guid PurchaseOrderLineId, decimal ReceivedQuantity, decimal DamagedQuantity,
    decimal ShortQuantity, string? ExceptionReason, string? LotOrHeatNumber,
    string? ManufacturerName, string? MtcReference);

public sealed record M07GoodsReceiptWrite(
    string IdempotencyKey, DateOnly ReceiptDate, string? VehicleNumber, string? DriverName,
    string? WeighbridgeSlipNumber, decimal? GrossWeight, decimal? TareWeight,
    string? AttachmentReference, string? Remarks, M07ReceiptLineWrite[] Lines, DirectSiteReceiptWrite? DirectSite = null);

public sealed record DirectSiteReceiptWrite(Guid TripId, string SupplierDeliveryReference);

public interface IDirectSiteReceiptOptions
{
    Task<Berynx.Application.Common.ApplicationResult> ListDirectSiteReceiptOptions(Guid actorId, Guid orderId, CancellationToken ct);
}
