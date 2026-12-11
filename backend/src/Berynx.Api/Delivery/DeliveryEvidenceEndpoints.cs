using Berynx.Api.Common;
using Berynx.Application.Delivery;
using Berynx.Application.Delivery.Commands.Evidence;
using Berynx.Application.Delivery.Queries;

namespace Berynx.Api.Delivery;

public static class DeliveryEvidenceEndpoints
{
    public static void MapDeliveryEvidenceEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/evidence/pending", async (
            GetPendingEvidenceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPendingEvidenceQuery(), ct)).ToHttpResult());

        api.MapGet("/trips/{tripId:guid}/evidence-review", async (
            Guid tripId, GetEvidenceReviewHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetEvidenceReviewQuery(tripId), ct)).ToHttpResult());

        api.MapPost("/trips/{tripId:guid}/evidence-review", async (
            Guid tripId, M08EvidenceReviewWrite request, ReviewEvidenceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ReviewEvidenceCommand(tripId, request), ct)).ToHttpResult());

        api.MapPost("/trips/{tripId:guid}/evidence", async (
            Guid tripId, M08EvidenceResubmissionWrite request, ResubmitEvidenceHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ResubmitEvidenceCommand(tripId, request), ct)).ToHttpResult());

        api.MapGet("/evidence/upload-policy", async (
            GetEvidenceUploadPolicyHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetEvidenceUploadPolicyQuery(), ct)).ToHttpResult());

        api.MapPost("/trips/{tripId:guid}/evidence-assets", async (
            Guid tripId, string purpose, string? fileName, HttpRequest request,
            UploadTripEvidenceHandler handler, CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(new UploadTripEvidenceCommand(
                tripId, purpose, fileName, request.ContentType, request.ContentLength, request.Body), ct);
            return MapUploadOutcome(outcome);
        });

        api.MapGet("/trips/{tripId:guid}/evidence-assets/pending", async (
            Guid tripId, GetPendingEvidenceScansHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetPendingEvidenceScansQuery(tripId), ct)).ToHttpResult());

        api.MapPost("/trips/{tripId:guid}/evidence-assets/{documentId:guid}/scan-retry", async (
            Guid tripId, Guid documentId, RetryEvidenceScanHandler handler, CancellationToken ct) =>
        {
            var outcome = await handler.HandleAsync(new RetryEvidenceScanCommand(tripId, documentId), ct);
            return MapUploadOutcome(outcome);
        });

        api.MapGet("/trips/{tripId:guid}/evidence/{documentId:guid}/content", async (
            Guid tripId, Guid documentId, ServeEvidenceHandler handler, HttpContext http, CancellationToken ct) =>
            await ServeFile(tripId, documentId, download: false, handler, http, ct));

        api.MapGet("/trips/{tripId:guid}/evidence/{documentId:guid}/download", async (
            Guid tripId, Guid documentId, ServeEvidenceHandler handler, HttpContext http, CancellationToken ct) =>
            await ServeFile(tripId, documentId, download: true, handler, http, ct));
    }

    private static async Task<IResult> ServeFile(
        Guid tripId, Guid documentId, bool download, ServeEvidenceHandler handler, HttpContext http, CancellationToken ct)
    {
        var file = await handler.HandleAsync(new ServeEvidenceQuery(tripId, documentId, download), ct);
        if (file is null) return Results.NotFound();
        http.Response.Headers["Cache-Control"] = "no-store";
        http.Response.Headers["X-Content-Type-Options"] = "nosniff";
        http.Response.Headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
        return Results.File(file.Content, file.ContentType, download ? file.FileName : null);
    }

    private static IResult MapUploadOutcome(DeliveryUploadOutcome outcome) => outcome.StatusCode switch
    {
        200 => Results.Ok(outcome.Payload),
        400 => Results.ValidationProblem(outcome.ValidationErrors!),
        404 => Results.NotFound(),
        503 => Results.Json(outcome.Payload, statusCode: StatusCodes.Status503ServiceUnavailable),
        _ => Results.Problem(statusCode: outcome.StatusCode, title: outcome.ProblemTitle, detail: outcome.ProblemDetail)
    };
}
