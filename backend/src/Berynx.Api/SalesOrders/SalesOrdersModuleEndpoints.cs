using Berynx.Api.Masters;
using Berynx.Api.Onboarding;
using Berynx.Application.Masters;
using Berynx.Application.SalesOrders;
using Berynx.Application.SalesOrders.Commands.Amendments;
using Berynx.Application.SalesOrders.Commands.Orders;
using Berynx.Application.SalesOrders.Commands.Schedules;
using Berynx.Application.SalesOrders.Commands.Settings;
using Berynx.Application.SalesOrders.Queries;
using Berynx.Infrastructure.SalesOrders;

namespace Berynx.Api.SalesOrders;

public static class SalesOrdersModuleEndpoints
{
    public static IServiceCollection AddSalesOrdersModule(this IServiceCollection services)
    {
        services.AddScoped<IMasterPricingResolver, M03MasterPricingAdapter>();
        services.AddScoped<ISalesOrderReadStore, EfSalesOrderReadStore>();
        services.AddScoped<IOrderOverviewReadStore, EfOrderOverviewReadStore>();
        services.AddOptions<OrderOverviewOptions>().BindConfiguration("Phase1:OrderOverview");
        services.AddScoped<ISalesOrderWriteStore, EfSalesOrderWriteStore>();

        services.AddScoped<GetDeliveryTolerancesHandler>();
        services.AddScoped<ListSalesOrdersHandler>();
        services.AddScoped<GetSalesOrderByIdHandler>();
        services.AddScoped<GetOrderOverviewHandler>();
        services.AddScoped<GetSalesOrderConfirmationHandler>();
        services.AddScoped<GetPendingOrdersReportHandler>();

        services.AddScoped<CreateDirectOrderHandler>();
        services.AddScoped<CreateFromQuotationHandler>();
        services.AddScoped<ConfirmSalesOrderHandler>();
        services.AddScoped<HoldSalesOrderHandler>();
        services.AddScoped<CancelSalesOrderHandler>();
        services.AddScoped<ShortCloseSalesOrderHandler>();
        services.AddScoped<ReverseShortCloseSalesOrderHandler>();
        services.AddScoped<AddDeliverySchedulesHandler>();
        services.AddScoped<ApplyDeliveryScheduleHandler>();
        services.AddScoped<ProposeSalesOrderAmendmentHandler>();
        services.AddScoped<ApplySalesOrderAmendmentHandler>();
        services.AddScoped<UpdateDeliveryTolerancesHandler>();

        return services;
    }

    public static void MapM06(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m06")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices
                .GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M06",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapSalesOrderEndpoints();
        api.MapDeliveryScheduleEndpoints();
        api.MapSalesOrderAmendmentEndpoints();
        api.MapSalesOrderSettingsEndpoints();
    }
}
