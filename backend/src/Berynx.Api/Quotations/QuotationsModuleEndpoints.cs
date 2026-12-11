using Berynx.Api.Onboarding;
using Berynx.Application.Quotations;
using Berynx.Application.Quotations.Commands;
using Berynx.Application.Quotations.Queries;
using Berynx.Infrastructure.Quotations;

namespace Berynx.Api.Quotations;

public static class QuotationsModuleEndpoints
{
    public static IServiceCollection AddQuotationsModule(this IServiceCollection services)
    {
        services.AddScoped<IM05CustomerOtpProvider, UnconfiguredM05CustomerOtpProvider>();
        services.AddScoped<IQuotationsReadStore, EfQuotationsReadStore>();
        services.AddScoped<IQuotationsWriteStore, EfQuotationsWriteStore>();
        services.AddScoped<QuotationQueryHandlers>();
        services.AddScoped<QuotationCommandHandlers>();
        return services;
    }

    public static void MapM05(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m05")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M05",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapQuotationEndpoints();

        var publicApi = app.MapGroup("/api/v1/m05/public/quotes").AllowAnonymous();
        publicApi.MapPublicQuotationEndpoints();
    }
}
