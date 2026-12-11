using Berynx.Api.Common;
using Berynx.Application.Accounting.Queries;

namespace Berynx.Api.Accounting;

public static class LedgerEndpoints
{
    public static void MapLedgerEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/trial-balance", async (
            DateOnly? asOf,
            Guid? branchId,
            GetTrialBalanceHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new GetTrialBalanceQuery(asOf, branchId), ct)).ToHttpResult());

        api.MapGet("/ledger", async (
            string? ledgerCode,
            Guid? branchId,
            DateOnly? from,
            DateOnly? to,
            GetLedgerBookHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new GetLedgerBookQuery(ledgerCode, branchId, from, to), ct)).ToHttpResult());
    }
}
