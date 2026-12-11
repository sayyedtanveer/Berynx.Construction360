using Berynx.Application.Common;

namespace Berynx.Application.Quality;

public interface IQualityWriteStore
{
    Task<ApplicationResult> CreateSampleAsync(
        Guid tenantId, Guid actorUserId, M19CreateSampleRequest request, CancellationToken ct);

    Task<ApplicationResult> RecordTestAsync(
        Guid tenantId, Guid actorUserId, Guid sampleId, int ageDays, M19RecordTestRequest request, CancellationToken ct);

    Task<ApplicationResult> SaveCriteriaAsync(
        Guid tenantId, Guid actorUserId, M19SaveCriteriaRequest request, CancellationToken ct);

    Task<ApplicationResult> CreateDisputeAsync(
        Guid tenantId, Guid actorUserId, M19CreateDisputeRequest request, CancellationToken ct);

    Task<ApplicationResult> ChangeDisputeAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ChangeDisputeRequest request, CancellationToken ct);

    Task<ApplicationResult> AddDisputeEvidenceAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, Guid documentId, CancellationToken ct);

    Task<object> RefreshRemindersAsync(
        Guid tenantId, Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    // Dispute financial resolution (BR-M19-dispute-financial)
    Task<ApplicationResult> ResolveDisputeWithCreditAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ResolveWithCreditRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> ResolveDisputeWithReplacementAsync(
        Guid tenantId, Guid actorUserId, Guid disputeId, M19ResolveWithReplacementRequest request,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    // Lot/heat traceability update (BR-M19-lot)
    Task<ApplicationResult> UpdateSampleTracingAsync(
        Guid tenantId, Guid actorUserId, Guid sampleId, M19UpdateSampleTracingRequest request, CancellationToken ct);
}
