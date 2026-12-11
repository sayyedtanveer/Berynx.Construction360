using Berynx.Api.Common;
using Berynx.Application.Promotion;
using Berynx.Application.Promotion.Commands;
using Berynx.Application.Promotion.Queries;

namespace Berynx.Api.Promotion;

public static class PromotionConsentEndpoints
{
    public static void MapPromotionConsentEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/consents", async (Guid? contactId,
            PromotionQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListConsentsQuery(contactId), ct)));

        api.MapPost("/consents", async (M17ConsentRequest request,
            PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new SaveConsentCommand(request), ct)).ToHttpResult());
    }
}
