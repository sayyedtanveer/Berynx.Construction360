namespace Berynx.Application.Invoicing;

public sealed record M10DraftChargeInput(
    Guid? SourceTripId,
    Guid? ChargeTypeId,
    string ChargeCode,
    string Description,
    string? SacCode,
    decimal Amount,
    decimal? TaxPercent = null,
    bool IsWaived = false,
    string? WaiverReason = null,
    string? OverrideReason = null);

public sealed record M10CreateDraftRequest(
    Guid[] ChallanIds, DateOnly InvoiceDate, string? Notes, string IdempotencyKey,
    string? BillingModeOverride = null, string? BillingModeOverrideReason = null,
    M10DraftChargeInput[]? Charges = null,
    string? PlaceOfSupplyStateCodeOverride = null, string? PlaceOfSupplyOverrideReason = null,
    bool? TcsOverrideApply = null, string? TcsOverrideReason = null);

public sealed record M10InvoiceActionRequest(long Version, string Reason);

public sealed record M10RecordEInvoiceRequest(
    long Version, string Irn, string AckNumber, DateTimeOffset AckAt,
    string? EwayBillNumber = null, DateTimeOffset? EwayBillValidUntil = null);

public sealed record M10CancelIrnRequest(long Version, string Reason);

public sealed record M10UpdateSettingsRequest(
    long Version, bool TcsEnabled, decimal TcsAnnualThreshold,
    decimal TcsRatePercent, int EInvoiceCancellationWindowHours);

// Pro-forma preview (BR-M10-12)
public sealed record M10ProformaPreviewParams(Guid[] ChallanIds, Guid? BranchId);

// Bulk invoice run (US-M10-06)
public sealed record M10BulkInvoiceRunRequest(
    Guid BranchId, DateOnly InvoiceDate, string IdempotencyKey,
    string? Notes = null);
