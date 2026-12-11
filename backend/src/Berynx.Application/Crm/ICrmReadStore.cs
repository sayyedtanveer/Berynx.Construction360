using Berynx.Application.Common;

namespace Berynx.Application.Crm;

public interface ICrmReadStore
{
    Task<object> ListEnquiries(
        Guid userId, string? q, string? status, Guid? ownerId, Guid? branchId, Guid? customerId,
        int page, int pageSize, CancellationToken ct);
    Task<ApplicationResult> GetEnquiryDetail(Guid userId, Guid enquiryId, CancellationToken ct);
    Task<ApplicationResult> GetAssignmentHistory(Guid userId, Guid enquiryId, CancellationToken ct);
    Task<object> ListFollowUps(Guid userId, string? bucket, CancellationToken ct);
    Task<object> GetAnalytics(Guid userId, DateOnly? from, DateOnly? to, Guid? ownerId, CancellationToken ct);
    Task<object> ListAssignmentRules(CancellationToken ct);
}
