using Berynx.Api.Onboarding;
using Berynx.Application.Reports;
using Berynx.Application.Reports.Queries;
using Berynx.Infrastructure.Reports;

namespace Berynx.Api.Reports;

public static class ReportsModuleEndpoints
{
    public static IServiceCollection AddReportsModule(this IServiceCollection services)
    {
        services.AddScoped<IReportsReadStore, EfReportsReadStore>();
        services.AddScoped<IReportsWriteStore, EfReportsWriteStore>();
        services.AddScoped<ReportQueryHandlers>();
        return services;
    }

    public static void MapM16(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m16")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M16",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapReportsEndpoints();
    }
}
