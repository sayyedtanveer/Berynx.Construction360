using Berynx.Api.Common;
using Berynx.Application.Accounting;
using Berynx.Application.Accounting.Commands.Periods;
using Berynx.Application.Accounting.Queries;
using Berynx.Domain.Accounting;

namespace Berynx.Api.Accounting;

public static class PeriodControlEndpoints
{
    public static void MapPeriodControlEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/periods", async (GetPeriodsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPeriodsQuery(), ct)).ToHttpResult());

        api.MapPost("/periods/lock", async (
            M12FinancialPeriod request,
            LockPeriodHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new LockPeriodCommand(request), ct)).ToHttpResult());

        api.MapPost("/periods/unlock", async (
            M12UnlockPeriodRequest request,
            UnlockPeriodHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new UnlockPeriodCommand(request), ct)).ToHttpResult());

        api.MapPost("/periods/year-end-close", async (
            M12YearEndCloseRequest request,
            YearEndCloseHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new YearEndCloseCommand(request), ct)).ToHttpResult());
    }
}
