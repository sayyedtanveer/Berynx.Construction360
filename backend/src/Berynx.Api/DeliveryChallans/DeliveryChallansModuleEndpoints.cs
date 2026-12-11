using Berynx.Api.Onboarding;
using Berynx.Application.DeliveryChallans;
using Berynx.Application.DeliveryChallans.Queries;
using Berynx.Infrastructure.DeliveryChallans;

namespace Berynx.Api.DeliveryChallans;

public static class DeliveryChallansModuleEndpoints
{
    public static IServiceCollection AddDeliveryChallansModule(this IServiceCollection services)
    {
        services.AddScoped<IChallanReadStore, EfChallanReadStore>();
        services.AddScoped<IChallanSyncService, EfChallanSyncService>();

        services.AddScoped<ListChallansHandler>();
        services.AddScoped<GetChallanByIdHandler>();
        services.AddScoped<PrintChallanHandler>();

        return services;
    }

    public static void MapM09(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m09")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M09",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapDeliveryChallanEndpoints();
    }
}
