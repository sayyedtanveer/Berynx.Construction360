using Berynx.Api.Onboarding;
using Berynx.Application.Documents;
using Berynx.Application.Documents.Commands;
using Berynx.Application.Documents.Queries;
using Berynx.Infrastructure.Documents;

namespace Berynx.Api.Documents;

public static class DocumentsModuleEndpoints
{
    public static IServiceCollection AddDocumentsModule(this IServiceCollection services)
    {
        services.AddScoped<IM18PlatformStore, EfM18PlatformStore>();
        services.AddScoped<PlatformQueryHandlers>();
        services.AddScoped<PlatformCommandHandlers>();
        return services;
    }

    public static void MapM18(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m18")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M18",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapPlatformEndpoints();
    }
}
