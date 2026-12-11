using Berynx.Domain.Tenancy;

namespace Berynx.Domain.SalesOrders;

public sealed class M06SalesOrder : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SalesOrderId { get; set; }
    public string Number { get; set; } = "";
    public DateOnly OrderDate { get; set; }
    public Guid? BranchId { get; set; }
    public Guid CustomerPartyId { get; set; }
    public string CustomerNameSnapshot { get; set; } = "";
    public Guid? SiteId { get; set; }
    public string SiteAddressSnapshot { get; set; } = "";
    public string? CustomerPoNumber { get; set; }
    public DateOnly? CustomerPoDate { get; set; }
    public string? CustomerPoAttachmentReference { get; set; }
    public Guid? SourceQuotationId { get; set; }
    public string? SourceQuotationNumber { get; set; }
    public Guid? SourceEnquiryId { get; set; }
    public string OrderType { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public Guid SalesOwnerUserId { get; set; }
    public DateOnly? RateValidityUntil { get; set; }
    public Guid? PaymentTermId { get; set; }
    public string PaymentTermsSnapshot { get; set; } = "";
    public string DeliveryTermsSnapshot { get; set; } = "";
    public string Notes { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal ChargesTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public string CreditStatus { get; set; } = "Unknown";
    public string CreditSnapshotJson { get; set; } = "{}";
    public string CostStatus { get; set; } = "Unavailable";
    public decimal? EstimatedMarginPercent { get; set; }
    public string? ConfirmedPurchaseCostsJson { get; set; }
    public string ApprovalSnapshotJson { get; set; } = "{}";
    public Guid? ApprovalRequestId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset? ShortClosedAt { get; set; }
    public string? ClosureReason { get; set; }
    public long Version { get; set; } = 1;
}
