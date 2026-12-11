using Berynx.Application.Common;

namespace Berynx.Application.Procurement;

public interface IProcurementWriteStore
{
    Task<ApplicationResult> CreatePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, M07PurchaseOrderWrite request, CancellationToken ct);

    Task<ApplicationResult> RequestPurchaseOrderApprovalAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct);

    Task<ApplicationResult> ReleasePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct);

    Task<ApplicationResult> RecordSupplierAcknowledgementAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct);

    Task<ApplicationResult> CancelPurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct);

    Task<ApplicationResult> ClosePurchaseOrderAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07VersionWrite request, CancellationToken ct);

    Task<ApplicationResult> UpdateReceiptTolerancesAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, M07ReceiptToleranceWrite request, CancellationToken ct);

    Task<ApplicationResult> CreateGoodsReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid purchaseOrderId, M07GoodsReceiptWrite request, CancellationToken ct);

    Task<ApplicationResult> PostGoodsReceiptAsync(
        Guid actorUserId, Guid tenantId, Guid goodsReceiptId, M07VersionWrite request, CancellationToken ct);
}
