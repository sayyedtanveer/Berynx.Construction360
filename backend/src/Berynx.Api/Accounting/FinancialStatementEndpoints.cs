using Berynx.Api.Common;
using Berynx.Application.Accounting.Queries;

namespace Berynx.Api.Accounting;

public static class FinancialStatementEndpoints
{
    public static void MapFinancialStatementEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/statements", async (
            DateOnly? from,
            DateOnly? to,
            Guid? branchId,
            GetFinancialStatementsHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new GetFinancialStatementsQuery(from, to, branchId), ct)).ToHttpResult());

        api.MapGet("/statements/tally-export", async (
            DateOnly from,
            DateOnly to,
            GetTallyXmlExportHandler handler,
            CancellationToken ct) =>
        {
            var xml = await handler.HandleAsync(new GetTallyXmlExportQuery(from, to), ct);
            return Results.Content(xml, "application/xml; charset=utf-8");
        });
    }
}
