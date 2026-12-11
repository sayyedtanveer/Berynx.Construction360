using Berynx.Application.Documents;

namespace Berynx.Application.Delivery;

public interface IDeliveryReadStore
{
    Task<object> GetDispatchBoardAsync(
        Guid actorUserId, DateOnly? date, Guid? plantId, Guid? branchId,
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<DeliveryPourScopeContext?> GetPourScopeAsync(Guid pourId, CancellationToken ct);
    Task<object?> GetPourDetailAsync(Guid pourId, bool canViewCost, CancellationToken ct);

    Task<DeliveryTripScopeContext?> GetTripScopeAsync(Guid tripId, CancellationToken ct);
    Task<object> GetPendingEvidenceAsync(
        Guid actorUserId, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);
    Task<object?> GetEvidenceReviewAsync(Guid tripId, CancellationToken ct);
    Task<M18DocumentContent?> OpenEvidenceForReviewAsync(Guid tripId, Guid documentId, Guid actorUserId, bool download, CancellationToken ct);
}

public sealed record DeliveryPourScopeContext(Guid BranchId, Guid? PlantId, Guid CreatedByUserId);
public sealed record DeliveryTripScopeContext(Guid BranchId, Guid? PlantId, Guid CreatedByUserId);
