using Berynx.Api.Onboarding;
using Berynx.Application.Accounting;
using Berynx.Application.Accounting.Commands.Accounts;
using Berynx.Application.Accounting.Commands.LedgerMappings;
using Berynx.Application.Accounting.Commands.Periods;
using Berynx.Application.Accounting.Commands.Vouchers;
using Berynx.Application.Accounting.Queries;
using Berynx.Infrastructure.Accounting;

namespace Berynx.Api.Accounting;

public static class AccountingModuleEndpoints
{
    public static IServiceCollection AddAccountingModule(this IServiceCollection services)
    {
        services.AddScoped<IAccountingReadStore, EfAccountingReadStore>();
        services.AddScoped<IAccountingWriteStore, EfAccountingWriteStore>();

        services.AddScoped<GetAccountsHandler>();
        services.AddScoped<ListVouchersHandler>();
        services.AddScoped<GetVoucherByIdHandler>();
        services.AddScoped<GetTrialBalanceHandler>();
        services.AddScoped<GetLedgerBookHandler>();
        services.AddScoped<GetFinancialStatementsHandler>();
        services.AddScoped<GetPeriodsHandler>();
        services.AddScoped<GetLedgerMappingsHandler>();
        services.AddScoped<GetTallyXmlExportHandler>();

        services.AddScoped<CreateAccountHandler>();
        services.AddScoped<RenameAccountHandler>();
        services.AddScoped<DeactivateAccountHandler>();
        services.AddScoped<PostManualVoucherHandler>();
        services.AddScoped<ReverseManualVoucherHandler>();
        services.AddScoped<LockPeriodHandler>();
        services.AddScoped<UnlockPeriodHandler>();
        services.AddScoped<YearEndCloseHandler>();
        services.AddScoped<CreateLedgerMappingHandler>();
        services.AddScoped<DeactivateLedgerMappingHandler>();

        return services;
    }

    public static void MapM12(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m12")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule("M12",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapChartOfAccountsEndpoints();
        api.MapLedgerMappingEndpoints();
        api.MapVoucherEndpoints();
        api.MapLedgerEndpoints();
        api.MapFinancialStatementEndpoints();
        api.MapPeriodControlEndpoints();
    }
}
