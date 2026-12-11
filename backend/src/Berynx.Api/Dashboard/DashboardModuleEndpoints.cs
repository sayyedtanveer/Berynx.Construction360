using Berynx.Api.Onboarding;
using Berynx.Application.Dashboard;
using Berynx.Application.Dashboard.Queries;
using Berynx.Infrastructure.Dashboard;

namespace Berynx.Api.Dashboard;

public static class DashboardModuleEndpoints
{
    public static IServiceCollection AddDashboardModule(this IServiceCollection services)
    {
        services.AddScoped<IDashboardReadStore, EfDashboardReadStore>();
        services.AddScoped<DashboardQueryHandlers>();
        services.AddScoped<EfOwnerBriefing>();
        return services;
    }

    public static void MapM15(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m15")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M15", false,
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapDashboardEndpoints();
    }
}
