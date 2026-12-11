using Berynx.Api.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Procurement.Commands.GoodsReceipts;
using Berynx.Application.Procurement.Queries;
using Berynx.Application.Tenancy;

namespace Berynx.Api.Procurement;

public static class GoodsReceiptEndpoints
{
    public static void MapGoodsReceiptEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/goods-receipts", async (
            int page, int pageSize, string? status, Guid? supplierPartyId,
            ListGoodsReceiptsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListGoodsReceiptsQuery(page, pageSize, status, supplierPartyId), ct)).ToHttpResult());

        api.MapGet("/goods-receipts/{goodsReceiptId:guid}", async (
            Guid goodsReceiptId, GetGoodsReceiptByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetGoodsReceiptByIdQuery(goodsReceiptId), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/goods-receipts", async (
            Guid purchaseOrderId, M07GoodsReceiptWrite request, CreateGoodsReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateGoodsReceiptCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapGet("/purchase-orders/{purchaseOrderId:guid}/direct-site-loads", async (Guid purchaseOrderId,
            ITenantModuleAccess access, IDirectSiteReceiptOptions store, CancellationToken ct) =>
        {
            await access.Require("M07", "m07.goods_receipts.direct_site", ct);
            return (await store.ListDirectSiteReceiptOptions((await access.CurrentUser(ct)).UserId, purchaseOrderId, ct)).ToHttpResult();
        });

        api.MapPost("/goods-receipts/{goodsReceiptId:guid}/post", async (
            Guid goodsReceiptId, M07VersionWrite request, PostGoodsReceiptHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PostGoodsReceiptCommand(goodsReceiptId, request), ct)).ToHttpResult());
    }
}
