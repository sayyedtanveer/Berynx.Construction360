using Berynx.Api.Onboarding;
using Berynx.Application.Invoicing;
using Berynx.Application.Invoicing.Commands.BulkInvoiceRun;
using Berynx.Application.Invoicing.Commands.CancelInvoiceDraft;
using Berynx.Application.Invoicing.Commands.CancelIrn;
using Berynx.Application.Invoicing.Commands.CancelPostedInvoice;
using Berynx.Application.Invoicing.Commands.CreateInvoiceDraft;
using Berynx.Application.Invoicing.Commands.PostInvoice;
using Berynx.Application.Invoicing.Commands.RecordEInvoice;
using Berynx.Application.Invoicing.Commands.UpdateInvoicingSettings;
using Berynx.Application.Invoicing.Queries.GetBulkInvoiceCandidates;
using Berynx.Application.Invoicing.Queries.GetEligibleChallans;
using Berynx.Application.Invoicing.Queries.GetInvoiceById;
using Berynx.Application.Invoicing.Queries.GetInvoicingSettings;
using Berynx.Application.Invoicing.Queries.GetProformaPreview;
using Berynx.Application.Invoicing.Queries.ListInvoices;
using Berynx.Infrastructure.Invoicing;

namespace Berynx.Api.Invoicing;

public static class InvoicingModuleEndpoints
{
    public static IServiceCollection AddInvoicingModule(this IServiceCollection services)
    {
        services.AddScoped<IInvoiceReadStore, EfInvoiceReadStore>();
        services.AddScoped<IInvoiceWriteStore, EfInvoiceWriteStore>();

        services.AddScoped<GetEligibleChallansHandler>();
        services.AddScoped<ListInvoicesHandler>();
        services.AddScoped<GetInvoiceByIdHandler>();
        services.AddScoped<GetInvoicingSettingsHandler>();
        services.AddScoped<GetProformaPreviewHandler>();
        services.AddScoped<GetBulkInvoiceCandidatesHandler>();

        services.AddScoped<CreateInvoiceDraftHandler>();
        services.AddScoped<BulkInvoiceRunHandler>();
        services.AddScoped<CancelInvoiceDraftHandler>();
        services.AddScoped<CancelInvoiceDraftHandler>();
        services.AddScoped<PostInvoiceHandler>();
        services.AddScoped<CancelPostedInvoiceHandler>();
        services.AddScoped<RecordEInvoiceHandler>();
        services.AddScoped<CancelIrnHandler>();
        services.AddScoped<UpdateInvoicingSettingsHandler>();

        return services;
    }

    public static void MapM10(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m10")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M10",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapInvoiceSettingsRoutes()
           .MapInvoiceRoutes()
           .MapEInvoiceRoutes();
    }
}
