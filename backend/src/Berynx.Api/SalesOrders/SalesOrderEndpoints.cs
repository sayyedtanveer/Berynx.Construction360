using System.Text;
using Berynx.Api.Common;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Commands.Orders;
using Berynx.Application.SalesOrders.Queries;
using Berynx.Application.Tenancy;
using Microsoft.Extensions.Options;

namespace Berynx.Api.SalesOrders;

public static class SalesOrderEndpoints
{
    public static void MapSalesOrderEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/orders", async (
            string? q, string? status, Guid? customerId, Guid? siteId, Guid? productId,
            Guid? branchId, DateOnly? from, DateOnly? to, int page, int pageSize,
            ListSalesOrdersHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListSalesOrdersQuery(
                q, status, customerId, siteId, productId, branchId, from, to, page, pageSize), ct)).ToHttpResult());

        api.MapGet("/orders/{orderId:guid}", async (
            Guid orderId, GetSalesOrderByIdHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetSalesOrderByIdQuery(orderId), ct)).ToHttpResult());

        api.MapGet("/order-overview/availability", async (
            ICurrentTenantContext tenant, IOptions<OrderOverviewOptions> options,
            ITenantModuleAccess access, CancellationToken ct) =>
        {
            await access.Require("M06", "m06.orders.view", ct);
            return Results.Ok(new { enabled = options.Value.TenantIds.Contains(tenant.TenantId) });
        });

        api.MapGet("/orders/{orderId:guid}/overview", async (
            Guid orderId, ICurrentTenantContext tenant, IOptions<OrderOverviewOptions> options,
            GetOrderOverviewHandler handler, CancellationToken ct) =>
            options.Value.TenantIds.Contains(tenant.TenantId)
                ? (await handler.HandleAsync(orderId,
                    options.Value.DeliveryReconciliationTenantIds.Contains(tenant.TenantId), ct)).ToHttpResult()
                : Results.NotFound());

        api.MapPost("/orders", async (
            M06DirectOrderWrite request, CreateDirectOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateDirectOrderCommand(request), ct)).ToHttpResult());

        api.MapPost("/orders/from-quotation/{quotationId:guid}", async (
            Guid quotationId, M06QuoteOrderWrite request, CreateFromQuotationHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateFromQuotationCommand(quotationId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/confirm", async (
            Guid orderId, M06ConfirmWrite request, ConfirmSalesOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ConfirmSalesOrderCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/hold", async (
            Guid orderId, M06StatusWrite request, HoldSalesOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new HoldSalesOrderCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/cancel", async (
            Guid orderId, M06StatusWrite request, CancelSalesOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelSalesOrderCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/short-close", async (
            Guid orderId, M06StatusWrite request, ShortCloseSalesOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ShortCloseSalesOrderCommand(orderId, request), ct)).ToHttpResult());

        api.MapPost("/orders/{orderId:guid}/reverse-short-close", async (
            Guid orderId, M06StatusWrite request, ReverseShortCloseSalesOrderHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReverseShortCloseSalesOrderCommand(orderId, request), ct)).ToHttpResult());

        api.MapGet("/orders/{orderId:guid}/confirmation", async (
            Guid orderId, GetSalesOrderConfirmationHandler handler, CancellationToken ct) =>
        {
            var html = await handler.HandleAsync(new GetSalesOrderConfirmationQuery(orderId), ct);
            return html is null
                ? Results.NotFound()
                : Results.Content(html, "text/html; charset=utf-8", Encoding.UTF8);
        });

        api.MapGet("/reports/pending-orders", async (
            Guid? customerId, Guid? siteId, Guid? productId, Guid? branchId, string? format,
            GetPendingOrdersReportHandler handler, CancellationToken ct) =>
        {
            var output = await handler.HandleAsync(
                new GetPendingOrdersReportQuery(customerId, siteId, productId, branchId, format), ct);
            return output.IsCsv
                ? Results.File(output.CsvBytes!, "text/csv; charset=utf-8", "m06-pending-orders.csv")
                : Results.Ok(output.JsonPayload);
        });
    }
}
