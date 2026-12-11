using Berynx.Api.Onboarding;
using Berynx.Application.Quality;
using Berynx.Application.Quality.Commands;
using Berynx.Application.Quality.Queries;
using Berynx.Infrastructure.Quality;

namespace Berynx.Api.Quality;

public static class QualityModuleEndpoints
{
    public static IServiceCollection AddQualityModule(this IServiceCollection services)
    {
        services.AddScoped<IQualityReadStore, EfQualityReadStore>();
        services.AddScoped<IQualityWriteStore, EfQualityWriteStore>();
        services.AddScoped<QualityQueryHandlers>();
        services.AddScoped<QualityCommandHandlers>();
        return services;
    }

    public static void MapM19(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m19")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M19",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapQualitySampleEndpoints();
        api.MapDisputeEndpoints();
    }
}
