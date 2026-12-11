using Berynx.Api.Common;
using Berynx.Application.Accounting;
using Berynx.Application.Accounting.Commands.Accounts;
using Berynx.Application.Accounting.Queries;

namespace Berynx.Api.Accounting;

public static class ChartOfAccountsEndpoints
{
    public static void MapChartOfAccountsEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/accounts", async (GetAccountsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetAccountsQuery(), ct)).ToHttpResult());

        api.MapPost("/accounts", async (
            M12AccountWrite request,
            CreateAccountHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new CreateAccountCommand(request), ct)).ToHttpResult());

        api.MapPut("/accounts/{code}", async (
            string code,
            M12AccountRename request,
            RenameAccountHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new RenameAccountCommand(code, request), ct)).ToHttpResult());

        api.MapPost("/accounts/{code}/deactivate", async (
            string code,
            M12AccountDeactivate request,
            DeactivateAccountHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new DeactivateAccountCommand(code, request), ct)).ToHttpResult());
    }
}
