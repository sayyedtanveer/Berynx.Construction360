using Berynx.Api.Common;
using Berynx.Application.Quality;
using Berynx.Application.Quality.Commands;
using Berynx.Application.Quality.Queries;

namespace Berynx.Api.Quality;

public static class QualitySampleEndpoints
{
    public static void MapQualitySampleEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/trip-options", async (QualityQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListQualityTripOptionsQuery(), ct)));

        api.MapGet("/samples", async (QualityQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListQualitySamplesQuery(), ct)));

        api.MapPost("/samples", async (M19CreateSampleRequest request,
            QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateQualitySampleCommand(request), ct)).ToHttpResult());

        api.MapPost("/samples/{sampleId:guid}/tests/{ageDays:int}", async (Guid sampleId, int ageDays,
            M19RecordTestRequest request, QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new RecordQualityTestCommand(sampleId, ageDays, request), ct)).ToHttpResult());

        api.MapGet("/samples/{sampleId:guid}/history", async (Guid sampleId,
            QualityQueryHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new GetSampleHistoryQuery(sampleId), ct)).ToHttpResult());

        api.MapPost("/samples/{sampleId:guid}/tracing", async (Guid sampleId,
            M19UpdateSampleTracingRequest request, QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new UpdateSampleTracingCommand(sampleId, request), ct)).ToHttpResult());

        api.MapGet("/criteria", async (QualityQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListQualityCriteriaQuery(), ct)));

        api.MapPost("/criteria", async (M19SaveCriteriaRequest request,
            QualityCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new SaveQualityCriteriaCommand(request), ct)).ToHttpResult());

        api.MapPost("/reminders/refresh", async (QualityCommandHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new RefreshQualityRemindersCommand(), ct)));

        api.MapGet("/reports", async (QualityQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new GetQualityReportQuery(), ct)));
    }
}
