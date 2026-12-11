using Berynx.Api.Onboarding;
using Berynx.Application.Promotion;
using Berynx.Application.Promotion.Commands;
using Berynx.Application.Promotion.Queries;
using Berynx.Infrastructure.Promotion;

namespace Berynx.Api.Promotion;

public static class PromotionModuleEndpoints
{
    public static IServiceCollection AddPromotionModule(this IServiceCollection services)
    {
        services.AddScoped<IPromotionReadStore, EfPromotionReadStore>();
        services.AddScoped<IPromotionWriteStore, EfPromotionWriteStore>();
        services.AddScoped<PromotionQueryHandlers>();
        services.AddScoped<PromotionCommandHandlers>();
        return services;
    }

    public static void MapM17(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m17")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M17",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapPromotionCatalogueEndpoints(app);
        api.MapPromotionConsentEndpoints();
        api.MapCampaignEndpoints();
    }
}
