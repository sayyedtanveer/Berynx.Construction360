using Berynx.Api.Common;
using Berynx.Application.Quality;
using Berynx.Application.Quality.Commands;
using Berynx.Application.Quality.Queries;

namespace Berynx.Api.Quality;

public static class DisputeEndpoints
{
    public static void MapDisputeEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/disputes", async (QualityQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListQualityDisputesQuery(), ct)));

        api.MapPost("/disputes", async (M19CreateDisputeRequest request,
            QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateDisputeCommand(request), ct)).ToHttpResult());

        api.MapPost("/disputes/{disputeId:guid}/status", async (Guid disputeId,
            M19ChangeDisputeRequest request, QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ChangeDisputeStatusCommand(disputeId, request), ct)).ToHttpResult());

        api.MapGet("/disputes/{disputeId:guid}/history", async (Guid disputeId,
            QualityQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetDisputeHistoryQuery(disputeId), ct)).ToHttpResult());

        api.MapPost("/disputes/{disputeId:guid}/evidence/{documentId:guid}", async (Guid disputeId, Guid documentId,
            QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new AddDisputeEvidenceCommand(disputeId, documentId), ct)).ToHttpResult());

        api.MapPost("/disputes/{disputeId:guid}/resolve-credit", async (Guid disputeId,
            M19ResolveWithCreditRequest request, QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ResolveDisputeWithCreditCommand(disputeId, request), ct)).ToHttpResult());

        api.MapPost("/disputes/{disputeId:guid}/resolve-replacement", async (Guid disputeId,
            M19ResolveWithReplacementRequest request, QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ResolveDisputeWithReplacementCommand(disputeId, request), ct)).ToHttpResult());
    }
}
