using Berynx.Application.Common;

namespace Berynx.Application.Quality;

public interface IQualityReadStore
{
    Task<IReadOnlyList<object>> ListTripOptionsAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<IReadOnlyList<object>> ListSamplesAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<IReadOnlyList<object>> ListCriteriaAsync(CancellationToken ct);

    Task<IReadOnlyList<object>> ListDisputesAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ApplicationResult> GetDisputeHistoryAsync(Guid actorUserId, Guid disputeId, CancellationToken ct);
    Task<ApplicationResult> GetSampleHistoryAsync(Guid actorUserId, Guid sampleId, CancellationToken ct);

    Task<object> GetQualityReportAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
}
