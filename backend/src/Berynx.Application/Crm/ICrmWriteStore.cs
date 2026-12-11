using Berynx.Application.Common;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.Crm;

public interface ICrmWriteStore
{
    Task<ApplicationResult> CreateEnquiry(Guid tenantId, M02User actor, EnquiryWrite request, CancellationToken ct);
    Task<ApplicationResult> UpdateEnquiry(Guid tenantId, M02User actor, Guid enquiryId, EnquiryWrite request, CancellationToken ct);
    Task<ApplicationResult> ChangeStatus(M02User actor, Guid enquiryId, StatusWrite request, CancellationToken ct);
    Task<ApplicationResult> AssignEnquiry(M02User actor, Guid enquiryId, AssignmentWrite request, CancellationToken ct);
    Task<ApplicationResult> AddActivity(M02User actor, Guid enquiryId, ActivityWrite request, CancellationToken ct);
    Task<ApplicationResult> CompleteFollowUp(M02User actor, Guid followUpId, FollowUpWrite request, CancellationToken ct);
    Task<ApplicationResult> CreateAssignmentRule(Guid tenantId, M02User actor, AssignmentRuleWrite request, CancellationToken ct);
    Task<ApplicationResult> UpdateAssignmentRule(Guid tenantId, M02User actor, Guid ruleId, AssignmentRuleWrite request, CancellationToken ct);
    Task<object> ReassignInactive(Guid tenantId, M02User actor, BulkReassignment[] requests, CancellationToken ct);
    Task<object> RefreshSlaNotifications(Guid tenantId, M02User actor, CancellationToken ct);
    Task<ApplicationResult> ReopenLost(M02User actor, Guid enquiryId, StatusWrite request, CancellationToken ct);
}
