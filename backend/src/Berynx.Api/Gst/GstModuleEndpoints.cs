using Berynx.Api.Onboarding;
using Berynx.Application.Gst;
using Berynx.Application.Gst.Commands;
using Berynx.Application.Gst.Queries;
using Berynx.Infrastructure.Gst;

namespace Berynx.Api.Gst;

public static class GstModuleEndpoints
{
    public static IServiceCollection AddGstModule(this IServiceCollection services)
    {
        services.AddScoped<IGstReadStore, EfGstReadStore>();
        services.AddScoped<IGstWriteStore, EfGstWriteStore>();
        services.AddScoped<GstQueryHandlers>();
        services.AddScoped<GstCommandHandlers>();
        return services;
    }

    public static void MapM13(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m13")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M13",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapGstReturnEndpoints();
        api.MapGstDocumentRegisterEndpoints();
    }
}
