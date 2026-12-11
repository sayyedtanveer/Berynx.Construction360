using Berynx.Api.Onboarding;
using Berynx.Api.Common;
using Berynx.Application.Procurement;
using Berynx.Application.Procurement.Commands.GoodsReceipts;
using Berynx.Application.Procurement.Commands.PurchaseOrders;
using Berynx.Application.Procurement.Commands.Settings;
using Berynx.Application.Procurement.Queries;
using Berynx.Application.Tenancy;
using Berynx.Infrastructure.Procurement;

namespace Berynx.Api.Procurement;

public static class ProcurementModuleEndpoints
{
    public static IServiceCollection AddProcurementModule(this IServiceCollection services)
    {
        services.AddScoped<IProcurementReadStore, EfProcurementReadStore>();
        services.AddScoped<EfProcurementWriteStore>();
        services.AddScoped<IProcurementWriteStore>(provider => provider.GetRequiredService<EfProcurementWriteStore>());
        services.AddScoped<IM07SupplierInvoices>(provider => provider.GetRequiredService<EfProcurementWriteStore>());
        services.AddScoped<IM07SupplierPayments>(provider => provider.GetRequiredService<EfProcurementWriteStore>());
        services.AddScoped<IDirectSiteReceiptOptions>(provider => provider.GetRequiredService<EfProcurementWriteStore>());

        services.AddScoped<ListPurchaseOrdersHandler>();
        services.AddScoped<GetPurchaseOrderByIdHandler>();
        services.AddScoped<GetPurchaseRateHistoryHandler>();
        services.AddScoped<ListPayablesHandler>();
        services.AddScoped<SupplierStatementHandler>();
        services.AddScoped<GetReceiptTolerancesHandler>();
        services.AddScoped<ListGoodsReceiptsHandler>();
        services.AddScoped<GetGoodsReceiptByIdHandler>();

        services.AddScoped<CreatePurchaseOrderHandler>();
        services.AddScoped<RequestPurchaseOrderApprovalHandler>();
        services.AddScoped<ReleasePurchaseOrderHandler>();
        services.AddScoped<RecordSupplierAcknowledgementHandler>();
        services.AddScoped<CancelPurchaseOrderHandler>();
        services.AddScoped<ClosePurchaseOrderHandler>();
        services.AddScoped<UpdateReceiptTolerancesHandler>();
        services.AddScoped<CreateGoodsReceiptHandler>();
        services.AddScoped<PostGoodsReceiptHandler>();

        return services;
    }

    public static void MapM07(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m07")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices
                .GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M07",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapPurchaseOrderEndpoints();
        api.MapSupplierOffers();
        api.MapGoodsReceiptEndpoints();
        api.MapProcurementSettingsEndpoints();
        api.MapSupplierPaymentEndpoints();
        api.MapSupplierStatementEndpoints();
        api.MapGet("/payables", async (ListPayablesHandler handler, CancellationToken ct,
            string? search, string? due, Guid? supplierId, Guid? branchId, bool msmeOnly = false, int page = 1, int pageSize = 25) =>
        {
            if (search?.Length > 120 || due is not (null or "overdue" or "upcoming"))
                return Results.BadRequest(new { detail = "Use a search of up to 120 characters and a valid due-date filter." });
            return (await handler.HandleAsync(new ListPayablesQuery(page, pageSize, search, due, msmeOnly, supplierId, branchId), ct)).ToHttpResult();
        });
        api.MapGet("/purchase-orders/{purchaseOrderId:guid}/supplier-invoice-matches", async (
            Guid purchaseOrderId, ITenantModuleAccess access, IM07SupplierInvoices invoices, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierInvoices.Permission, ct);
            return (await invoices.Options((await access.CurrentUser(ct)).UserId, purchaseOrderId, ct)).ToHttpResult();
        });
        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/supplier-invoices", async (
            Guid purchaseOrderId, M07SupplierInvoiceSubmission request, ITenantModuleAccess access,
            ICurrentTenantContext tenant, IM07SupplierInvoices invoices, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierInvoices.Permission, ct);
            return (await invoices.Submit((await access.CurrentUser(ct)).UserId, tenant.TenantId,
                purchaseOrderId, request, ct)).ToHttpResult();
        });
        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/supplier-invoices/{supplierInvoiceId:guid}/post", async (
            Guid purchaseOrderId, Guid supplierInvoiceId, ITenantModuleAccess access,
            IM07SupplierInvoices invoices, ICurrentTenantContext tenant, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierInvoices.Permission, ct);
            return (await invoices.Resume((await access.CurrentUser(ct)).UserId, tenant.TenantId,
                purchaseOrderId, supplierInvoiceId, ct)).ToHttpResult();
        });
        api.MapPost("/purchase-orders/{purchaseOrderId:guid}/supplier-invoices/{supplierInvoiceId:guid}/reverse", async (
            Guid purchaseOrderId, Guid supplierInvoiceId, M07SupplierInvoiceReversal request,
            ITenantModuleAccess access, IM07SupplierInvoices invoices, ICurrentTenantContext tenant, CancellationToken ct) =>
        {
            await access.Require("M07", IM07SupplierInvoices.ReversePermission, ct);
            return (await invoices.Reverse((await access.CurrentUser(ct)).UserId, tenant.TenantId,
                purchaseOrderId, supplierInvoiceId, request, ct)).ToHttpResult();
        });
    }
}
