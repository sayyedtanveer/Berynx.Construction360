using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Procurement.Commands.GoodsReceipts;

public sealed record CreateGoodsReceiptCommand(Guid PurchaseOrderId, M07GoodsReceiptWrite Request);
public sealed record PostGoodsReceiptCommand(Guid GoodsReceiptId, M07VersionWrite Request);

public sealed class CreateGoodsReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(CreateGoodsReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.goods_receipts.create", ct);
        ValidateGoodsReceipt(command.Request);
        return await store.CreateGoodsReceiptAsync(actor.UserId, tenant.TenantId, command.PurchaseOrderId, command.Request, ct);
    }

    private static void ValidateGoodsReceipt(M07GoodsReceiptWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length > 100)
            throw new ValidationException("An idempotency key of 1–100 characters is required.");
        if (request.Lines is null || request.Lines.Length is 0 or > 100 ||
            request.Lines.Select(x => x.PurchaseOrderLineId).Distinct().Count() != request.Lines.Length)
            throw new ValidationException("A goods receipt requires 1–100 distinct purchase-order lines.");
        if (request.Lines.Any(x => x.PurchaseOrderLineId == Guid.Empty ||
                x.ReceivedQuantity <= 0 || decimal.Round(x.ReceivedQuantity, 3) != x.ReceivedQuantity ||
                x.DamagedQuantity < 0 || x.ShortQuantity < 0))
            throw new ValidationException("Receipt quantities are invalid.");
        if (request.GrossWeight is < 0 || request.TareWeight is < 0 ||
            request.GrossWeight is not null && request.TareWeight is not null &&
                request.TareWeight > request.GrossWeight)
            throw new ValidationException("Gross and tare weights are invalid.");
        if (request.VehicleNumber?.Length > 32 || request.DriverName?.Length > 120 ||
            request.WeighbridgeSlipNumber?.Length > 80 || request.AttachmentReference?.Length > 500 ||
            request.Remarks?.Length > 2000)
            throw new ValidationException("A goods receipt field exceeds its maximum length.");
        if (request.DirectSite is { } direct && (direct.TripId == Guid.Empty ||
                direct.SupplierDeliveryReference?.Trim() is not { Length: > 0 and <= 100 } reference || reference.Any(char.IsControl) ||
                request.Lines.Length != 1 || request.ReceiptDate == default))
            throw new ValidationException("Direct-site receipt needs one arrived supplier load, its document reference and receipt date.");
    }
}

public sealed class PostGoodsReceiptHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IProcurementWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(PostGoodsReceiptCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M07", "m07.goods_receipts.post", ct);
        return await store.PostGoodsReceiptAsync(actor.UserId, tenant.TenantId, command.GoodsReceiptId, command.Request, ct);
    }
}
