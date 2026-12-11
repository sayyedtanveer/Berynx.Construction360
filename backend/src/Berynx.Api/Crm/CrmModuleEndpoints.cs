using Berynx.Api.Onboarding;
using Berynx.Application.Crm;
using Berynx.Application.Crm.Commands;
using Berynx.Application.Crm.Queries;
using Berynx.Infrastructure.Crm;

namespace Berynx.Api.Crm;

public static class CrmModuleEndpoints
{
    public static IServiceCollection AddCrmModule(this IServiceCollection services)
    {
        services.AddScoped<ICrmReadStore, EfCrmReadStore>();
        services.AddScoped<ICrmWriteStore, EfCrmWriteStore>();
        services.AddScoped<CrmQueryHandlers>();
        services.AddScoped<CrmCommandHandlers>();
        return services;
    }

    public static void MapM04(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m04")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M04",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapEnquiryEndpoints();
        api.MapAssignmentSlaEndpoints();
    }
}
