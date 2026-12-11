using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Procurement;

public sealed class M07GoodsReceiptLine : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid GoodsReceiptLineId { get; set; }
    public Guid GoodsReceiptId { get; set; }
    public Guid PurchaseOrderLineId { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal DamagedQuantity { get; set; }
    public decimal ShortQuantity { get; set; }
    public string? ExceptionReason { get; set; }
    public string? LotOrHeatNumber { get; set; }
    public string? ManufacturerName { get; set; }
    public string? MtcReference { get; set; }
}
