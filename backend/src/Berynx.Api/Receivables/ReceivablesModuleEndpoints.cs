using Berynx.Api.Onboarding;
using Berynx.Application.Receivables;
using Berynx.Application.Receivables.Commands.CancelReceipt;
using Berynx.Application.Receivables.Commands.ChequeAction;
using Berynx.Application.Receivables.Commands.CreateReceiptDraft;
using Berynx.Application.Receivables.Commands.Notes;
using Berynx.Application.Receivables.Commands.PostReceipt;
using Berynx.Application.Receivables.Commands.Promises;
using Berynx.Application.Receivables.Commands.ReconcileReceipt;
using Berynx.Application.Receivables.Commands.RefundAdvance;
using Berynx.Application.Receivables.Commands.WriteOff;
using Berynx.Application.Receivables.Queries;
using Berynx.Infrastructure.Receivables;

namespace Berynx.Api.Receivables;

public static class ReceivablesModuleEndpoints
{
    public static IServiceCollection AddReceivablesModule(this IServiceCollection services)
    {
        services.AddScoped<IReceivablesReadStore, EfReceivablesReadStore>();
        services.AddScoped<IReceivablesWriteStore, EfReceivablesWriteStore>();

        services.AddScoped<GetReceiptOptionsHandler>();
        services.AddScoped<GetOpenInvoicesHandler>();
        services.AddScoped<GetCustomerStatementHandler>();
        services.AddScoped<ListReceiptsHandler>();
        services.AddScoped<ListNotesHandler>();
        services.AddScoped<GetReceiptRecordHandler>();
        services.AddScoped<GetNoteRecordHandler>();
        services.AddScoped<GetUnreconciledReceiptsHandler>();

        services.AddScoped<CreateReceiptDraftHandler>();
        services.AddScoped<PostReceiptHandler>();
        services.AddScoped<CancelReceiptHandler>();
        services.AddScoped<ChequeActionHandler>();
        services.AddScoped<RefundAdvanceHandler>();
        services.AddScoped<CreateNoteDraftHandler>();
        services.AddScoped<PostNoteHandler>();
        services.AddScoped<CancelNoteHandler>();
        services.AddScoped<CreatePromiseHandler>();
        services.AddScoped<ReconcileReceiptHandler>();
        services.AddScoped<WriteOffReceiptHandler>();

        return services;
    }

    public static void MapM11(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m11")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M11",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapReceiptRoutes()
           .MapCreditDebitNoteRoutes()
           .MapCollectionPromiseRoutes();
    }
}
