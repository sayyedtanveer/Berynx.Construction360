using Berynx.Api.Onboarding;
using Berynx.Application.Delivery;
using Berynx.Application.Delivery.Commands.Evidence;
using Berynx.Application.Delivery.Commands.Pours;
using Berynx.Application.Delivery.Commands.Trips;
using Berynx.Application.Delivery.Queries;
using Berynx.Infrastructure.Delivery;

namespace Berynx.Api.Delivery;

public static class DeliveryModuleEndpoints
{
    public static IServiceCollection AddDeliveryModule(this IServiceCollection services)
    {
        services.AddScoped<IDeliveryReadStore, EfDeliveryReadStore>();
        services.AddScoped<EfDeliveryWriteStore>();
        services.AddScoped<IDeliveryWriteStore>(provider => provider.GetRequiredService<EfDeliveryWriteStore>());
        services.AddScoped<ISupplierTransportOptions>(provider => provider.GetRequiredService<EfDeliveryWriteStore>());

        services.AddScoped<GetDispatchBoardHandler>();
        services.AddScoped<GetPourByIdHandler>();
        services.AddScoped<GetPendingEvidenceHandler>();
        services.AddScoped<GetEvidenceReviewHandler>();
        services.AddScoped<GetEvidenceUploadPolicyHandler>();
        services.AddScoped<GetPendingEvidenceScansHandler>();
        services.AddScoped<ServeEvidenceHandler>();

        services.AddScoped<CreatePourHandler>();
        services.AddScoped<PlanTripsHandler>();
        services.AddScoped<RecordTripActionHandler>();
        services.AddScoped<ReviewEvidenceHandler>();
        services.AddScoped<ResubmitEvidenceHandler>();
        services.AddScoped<UploadTripEvidenceHandler>();
        services.AddScoped<RetryEvidenceScanHandler>();

        return services;
    }

    public static void MapM08(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m08")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices
                .GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M08",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapDispatchBoardEndpoints();
        api.MapDeliveryPourEndpoints();
        api.MapDeliveryTripEndpoints();
        api.MapDeliveryEvidenceEndpoints();
    }
}
