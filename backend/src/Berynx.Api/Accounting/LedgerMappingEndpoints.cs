using Berynx.Api.Common;
using Berynx.Application.Accounting;
using Berynx.Application.Accounting.Commands.LedgerMappings;
using Berynx.Application.Accounting.Queries;

namespace Berynx.Api.Accounting;

public static class LedgerMappingEndpoints
{
    public static void MapLedgerMappingEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/ledger-mappings", async (GetLedgerMappingsHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetLedgerMappingsQuery(), ct)).ToHttpResult());

        api.MapPost("/ledger-mappings", async (
            M12LedgerMappingCreateRequest request,
            CreateLedgerMappingHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new CreateLedgerMappingCommand(request), ct)).ToHttpResult());

        api.MapPost("/ledger-mappings/{mappingId:guid}/deactivate", async (
            Guid mappingId,
            M12LedgerMappingDeactivateRequest request,
            DeactivateLedgerMappingHandler handler,
            CancellationToken ct) =>
            (await handler.HandleAsync(new DeactivateLedgerMappingCommand(mappingId, request), ct)).ToHttpResult());
    }
}
