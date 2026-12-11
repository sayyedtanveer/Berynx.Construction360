using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07PurchaseOrder : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public string Number { get; set; } = "";
    public DateOnly OrderDate { get; set; }
    public Guid? BranchId { get; set; }
    public Guid SupplierPartyId { get; set; }
    public Guid? SourceSalesOrderId { get; set; }
    public Guid? SiteId { get; set; }
    public string SupplierNameSnapshot { get; set; } = "";
    public string SupplierGstinSnapshot { get; set; } = "";
    public string Status { get; set; } = "Draft";
    public DateOnly? ExpectedDate { get; set; }
    public string PaymentTermsSnapshot { get; set; } = "";
    public string DeliveryTermsSnapshot { get; set; } = "";
    public string Notes { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal ChargesTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal Total { get; set; }
    public Guid? ApprovalRequestId { get; set; }
    public string ApprovalSnapshotJson { get; set; } = "{}";
    public string IdempotencyKey { get; set; } = "";
    public Guid CreatedByUserId { get; set; }
    public string? ClosureReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public long Version { get; set; } = 1;
}
