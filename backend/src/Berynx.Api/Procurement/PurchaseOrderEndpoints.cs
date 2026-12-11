using Berynx.Api.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Procurement.Commands.PurchaseOrders;
using Berynx.Application.Procurement.Queries;

namespace Berynx.Api.Procurement;

public static class PurchaseOrderEndpoints
{
    public static void MapPurchaseOrderEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/purchase-orders", async (
            int page, int pageSize, string? status, Guid? supplierPartyId, Guid? salesOrderId,
            ListPurchaseOrdersHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListPurchaseOrdersQuery(
                page, pageSize, status, supplierPartyId, salesOrderId), ct)).ToHttpResult());

        api.MapGet("/purchase-orders/{purchaseOrderId:guid}", async (
            Guid purchaseOrderId, GetPurchaseOrderByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPurchaseOrderByIdQuery(purchaseOrderId), ct)).ToHttpResult());

        api.MapPost("/purchase-orders", async (
            M07PurchaseOrderWrite request, CreatePurchaseOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreatePurchaseOrderCommand(request), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/request-approval", async (
            Guid purchaseOrderId, M07VersionWrite request, RequestPurchaseOrderApprovalHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RequestPurchaseOrderApprovalCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/release", async (
            Guid purchaseOrderId, M07VersionWrite request, ReleasePurchaseOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReleasePurchaseOrderCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/supplier-acknowledgement", async (
            Guid purchaseOrderId, M07VersionWrite request, RecordSupplierAcknowledgementHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new RecordSupplierAcknowledgementCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/cancel", async (
            Guid purchaseOrderId, M07VersionWrite request, CancelPurchaseOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelPurchaseOrderCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/close", async (
            Guid purchaseOrderId, M07VersionWrite request, ClosePurchaseOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ClosePurchaseOrderCommand(purchaseOrderId, request), ct)).ToHttpResult());

        api.MapGet("/purchase-rates", async (
            Guid supplierPartyId, Guid productId, GetPurchaseRateHistoryHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPurchaseRateHistoryQuery(supplierPartyId, productId), ct)).ToHttpResult());
    }
}
