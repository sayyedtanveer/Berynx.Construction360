using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.IdentityAccess.Queries;

public sealed record GetApprovalRulesQuery;
public sealed record GetApprovalInboxQuery;
public sealed record GetOwnApprovalQuery(Guid RequestId);
public sealed record GetNotificationsQuery;

public sealed class GetApprovalRulesHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<ApprovalRuleDto>> Handle(GetApprovalRulesQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "approvals.view", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        var canViewCost = await access.CanAccess(current.UserId, "global.view_cost", null, null, null, ct);
        return await readStore.GetApprovalRules(canViewCost, ct);
    }
}

public sealed class GetApprovalInboxHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<ApprovalInboxItemDto>> Handle(GetApprovalInboxQuery query, CancellationToken ct)
    {
        await access.Require("approvals.view", ct);
        var current = await access.CurrentUser(ct);
        return await readStore.GetApprovalInbox(current, ct);
    }

    public async Task<OwnApprovalDto?> Handle(GetOwnApprovalQuery query, CancellationToken ct)
    {
        await access.Require("approvals.view", ct);
        var current = await access.CurrentUser(ct);
        return await readStore.GetOwnApproval(current.UserId, query.RequestId, ct);
    }
}

public sealed class GetNotificationsHandler(IM02Access access, IIdentityAccessReadStore readStore)
{
    public async Task<IReadOnlyList<M02Notification>> Handle(GetNotificationsQuery query, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        return await readStore.GetNotifications(current.UserId, ct);
    }
}
