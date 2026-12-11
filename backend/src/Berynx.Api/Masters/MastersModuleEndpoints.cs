using Berynx.Api.Onboarding;
using Berynx.Application.Masters;
using Berynx.Application.Masters.Commands;
using Berynx.Application.Masters.Queries;
using Berynx.Infrastructure.Masters;

namespace Berynx.Api.Masters;

public static class MastersModuleEndpoints
{
    public static IServiceCollection AddMastersModule(this IServiceCollection services)
    {
        services.AddScoped<IMasterService>(sp => sp.GetRequiredService<M03MasterService>());

        services.AddScoped<IMastersReadStore, EfMastersReadStore>();
        services.AddScoped<IMastersWriteStore, EfMastersWriteStore>();

        services.AddScoped<PartyCustomerQueryHandlers>();
        services.AddScoped<SiteContactQueryHandlers>();
        services.AddScoped<CatalogTaxPricingQueryHandlers>();
        services.AddScoped<FleetCommercialQueryHandlers>();

        services.AddScoped<PartyCustomerCommandHandlers>();
        services.AddScoped<SiteContactCommandHandlers>();
        services.AddScoped<CatalogTaxPricingCommandHandlers>();
        services.AddScoped<FleetCommercialImportCommandHandlers>();

        return services;
    }

    public static void MapM03(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m03")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M03",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapPartyEndpoints();
        api.MapSiteContactEndpoints();
        api.MapCatalogTaxEndpoints();
        api.MapPricingEndpoints();
        api.MapFleetEndpoints();
        api.MapCommercialImportEndpoints();
    }
}
