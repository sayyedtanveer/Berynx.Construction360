using Berynx.Api.Common;
using Berynx.Application.Receivables;
using Berynx.Application.Receivables.Commands.Promises;

namespace Berynx.Api.Receivables;

public static class CollectionPromiseEndpoints
{
    public static RouteGroupBuilder MapCollectionPromiseRoutes(this RouteGroupBuilder api)
    {
        api.MapPost("/promises", async (
            M11PromiseWrite request, CreatePromiseHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreatePromiseCommand(request), ct)).ToHttpResult());

        return api;
    }
}
