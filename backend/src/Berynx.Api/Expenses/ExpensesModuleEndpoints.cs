using Berynx.Api.Onboarding;
using Berynx.Application.Expenses;
using Berynx.Application.Expenses.Commands;
using Berynx.Application.Expenses.Queries;
using Berynx.Infrastructure.Expenses;

namespace Berynx.Api.Expenses;

public static class ExpensesModuleEndpoints
{
    public static IServiceCollection AddExpensesModule(this IServiceCollection services)
    {
        services.AddScoped<IExpensesReadStore, EfExpensesReadStore>();
        services.AddScoped<IExpensesWriteStore, EfExpensesWriteStore>();
        services.AddScoped<ExpenseQueryHandlers>();
        services.AddScoped<ExpenseCommandHandlers>();
        return services;
    }

    public static void MapM14(this WebApplication app)
    {
        var api = app.MapGroup("/api/v1/m14")
            .RequireAuthorization(policy => policy.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            await authorization.RequireModule(
                "M14",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                cancellationToken: context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapExpenseEndpoints();
    }
}
