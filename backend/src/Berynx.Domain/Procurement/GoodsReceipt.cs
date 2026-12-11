using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07GoodsReceipt : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public string Number { get; set; } = "";
    public DateOnly ReceiptDate { get; set; }
    public Guid BranchId { get; set; }
    public Guid PurchaseOrderId { get; set; }
    public Guid SupplierPartyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid? DirectSiteTripId { get; set; }
    public string? SupplierDeliveryReference { get; set; }
    public string? SupplierDeliveryReferenceKey { get; set; }
    public string Status { get; set; } = "Draft";
    public string? VehicleNumber { get; set; }
    public string? DriverName { get; set; }
    public string? WeighbridgeSlipNumber { get; set; }
    public decimal? GrossWeight { get; set; }
    public decimal? TareWeight { get; set; }
    public decimal? NetWeight { get; set; }
    public string? AttachmentReference { get; set; }
    public string? Remarks { get; set; }
    public Guid ReceivedByUserId { get; set; }
    public Guid? ApprovalRequestId { get; set; }
    public string IdempotencyKey { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PostedAt { get; set; }
    public long Version { get; set; } = 1;
}
