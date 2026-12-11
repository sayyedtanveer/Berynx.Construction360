using Berynx.Application.Common;

namespace Berynx.Application.Delivery;

public interface IDeliveryWriteStore
{
    Task<ApplicationResult> CreatePourAsync(
        Guid actorUserId, Guid tenantId, string actorSubject, M08PourWrite request, CancellationToken ct);

    Task<ApplicationResult> PlanTripsAsync(
        Guid actorUserId, Guid tenantId, Guid pourId, M08TripPlanWrite request, CancellationToken ct);

    Task<ApplicationResult> RecordTripActionAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08TripActionWrite request, CancellationToken ct);

    Task<ApplicationResult> ReviewEvidenceAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08EvidenceReviewWrite request, CancellationToken ct);

    Task<ApplicationResult> ResubmitEvidenceAsync(
        Guid actorUserId, Guid tenantId, Guid tripId, M08EvidenceResubmissionWrite request, CancellationToken ct);

    Task<DeliveryUploadOutcome> UploadTripEvidenceAsync(
        Guid actorUserId, Guid tripId, string purpose, string? fileName,
        string? contentType, long? contentLength, Stream body, CancellationToken ct);

    Task<DeliveryUploadOutcome> RetryEvidenceScanAsync(
        Guid actorUserId, Guid tripId, Guid documentId, CancellationToken ct);
}

public sealed record DeliveryUploadOutcome(
    int StatusCode,
    object? Payload = null,
    string? ProblemTitle = null,
    string? ProblemDetail = null,
    Dictionary<string, string[]>? ValidationErrors = null);
