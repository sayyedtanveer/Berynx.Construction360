namespace Berynx.Application.DeliveryChallans;

public interface IChallanReadStore
{
    Task<object> ListChallansAsync(
        string? status, Guid? branchId, Guid? customerId, DateOnly? from, DateOnly? to,
        int page, int pageSize, IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, CancellationToken ct);

    Task<ChallanDetailReadModel?> GetChallanDetailAsync(Guid challanId, CancellationToken ct);

    Task<ChallanPrintReadModel?> GetChallanPrintAsync(Guid challanId, CancellationToken ct);
}

public sealed record ChallanDetailReadModel(Guid BranchId, object Payload);
public sealed record ChallanPrintReadModel(Guid BranchId, string Html);
