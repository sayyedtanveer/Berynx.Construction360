using Berynx.Api.Common;
using Berynx.Application.Documents;
using Berynx.Application.Documents.Commands;
using Berynx.Application.Documents.Queries;

namespace Berynx.Api.Documents;

public static class PlatformEndpoints
{
    public static void MapPlatformEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/imports", async (string? importType, PlatformQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListImportBatchesQuery(importType), ct)));

        api.MapPost("/imports", async (M18ImportRequest request, PlatformCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ImportDataCommand(request), ct)).ToHttpResult());

        api.MapPost("/imports/{batchId:guid}/undo", async (Guid batchId, M18UndoImportRequest request, PlatformCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new UndoImportCommand(batchId, request), ct)).ToHttpResult());

        api.MapGet("/search", async (string term, int? limit, PlatformQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GlobalSearchQuery(term, limit ?? 10), ct)));
    }
}
