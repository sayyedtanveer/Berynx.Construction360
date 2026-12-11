namespace Berynx.Application.Gst;

public sealed record M13MarkFiledRequest(DateOnly PeriodStart, string? ExternalAcknowledgement);
public sealed record M13ExceptionReviewRequest(DateOnly PeriodStart, Guid InvoiceId, string ExceptionCode, string ReviewNote);

public sealed record GstOutwardMovement(Guid DocumentId, string DocumentNumber, string Kind, Guid? InvoiceId,
    string? InvoiceNumber, Guid BranchId, Guid VoucherId, string VoucherNumber, DateOnly VoucherDate,
    Guid? ReversalOfVoucherId, decimal Taxable, decimal Cgst, decimal Sgst, decimal Igst,
    string? CustomerName = null, string? CustomerGstin = null, string? PlaceOfSupply = null)
{
    public decimal OutputTax => Cgst + Sgst + Igst;
}

public sealed record GstPurchaseTaxRow(Guid SupplierInvoiceId, string SupplierInvoiceNumber,
    Guid? PurchaseOrderId, string SupplierName, DateOnly SupplierInvoiceDate,
    Guid VoucherId, string VoucherNumber, DateOnly VoucherDate, Guid BranchId, bool IsReversal,
    decimal BookedEligibleTax, decimal BookedIneligibleTax);

public sealed record GstDocumentRegisterFilter(DateOnly PeriodStart, string? IrnStatus, string? EwayStatus);

public sealed record GstDocumentRegisterRow
{
    public Guid InvoiceId { get; init; }
    public Guid BranchId { get; init; }
    public required string Number { get; init; }
    public DateOnly InvoiceDate { get; init; }
    public required string CustomerName { get; init; }
    public required string InvoiceStatus { get; init; }
    public required string RecordedEInvoiceStatus { get; init; }
    public required string IrnStatus { get; init; }
    public string? Irn { get; init; }
    public string? AckNumber { get; init; }
    public DateTimeOffset? AckAt { get; init; }
    public DateTimeOffset? IrnCancelledAt { get; init; }
    public required string EwayStatus { get; init; }
    public string? EwayBillNumber { get; init; }
    public DateTimeOffset? EwayBillValidUntil { get; init; }
}

public sealed record GstDocumentRegisterPage(GstDocumentRegisterRow[] Rows, int Total, int Page, int PageSize,
    DateTimeOffset AsOf, bool CanExport);

public sealed record GstDocumentRegisterExport(GstDocumentRegisterRow[] Rows, DateTimeOffset AsOf);
