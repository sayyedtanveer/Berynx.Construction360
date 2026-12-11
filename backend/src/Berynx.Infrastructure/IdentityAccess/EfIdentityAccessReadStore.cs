using Berynx.Application.IdentityAccess;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Berynx.Infrastructure.IdentityAccess;

public sealed class EfIdentityAccessReadStore(
    BerynxDbContext db,
    IM02Access access,
    ITenantEntitlementService entitlements,
    IConfiguration? configuration = null) : IIdentityAccessReadStore
{
    public async Task<SecurityPolicyDto> GetSecurityPolicy(Guid tenantId, CancellationToken ct)
    {
        var row = await db.Set<Tenant>().SingleAsync(x => x.TenantId == tenantId, ct);
        var policy = OnboardingStore.Decode(row).Security;
        return new SecurityPolicyDto(
            policy.RequireMfaForTenantAdmins,
            policy.RequireMfaForAccounts,
            row.Version);
    }

    public async Task<IReadOnlyList<UserListItemDto>> GetUsers(CancellationToken ct)
    {
        var users = await db.Set<M02User>().OrderBy(x => x.DisplayName).ToListAsync(ct);
        var roleRows = await (
            from assignment in db.Set<M02UserRole>()
            join role in db.Set<M02Role>()
                on new { assignment.TenantId, assignment.RoleId } equals new { role.TenantId, role.RoleId }
            select new UserRoleAssignmentDto(assignment.UserId, role.RoleKey, role.Name, assignment.ScopeType, assignment.ScopeId)
        ).ToListAsync(ct);

        return users.Select(user => new UserListItemDto(
            user.UserId,
            user.Email,
            user.Mobile,
            user.DisplayName,
            user.Status,
            user.InviteExpiresAt,
            user.InvitationDeliveredAt,
            user.Version,
            roleRows.Where(x => x.UserId == user.UserId).ToList())).ToList();
    }

    public async Task<ScopesDto> GetScopes(Guid tenantId, CancellationToken ct)
    {
        var setupTenant = await db.Set<Tenant>().SingleAsync(x => x.TenantId == tenantId, ct);
        var setup = OnboardingStore.Decode(setupTenant);
        return new ScopesDto(
            setup.Branches.Select(x => new ScopeOptionDto(x.Id, x.Name)).ToList(),
            setup.Plants.Select(x => new ScopeOptionDto(x.Id, x.Name)).ToList());
    }

    public async Task<UserContextDto> GetUserContext(Guid tenantId, M02User current, CancellationToken ct)
    {
        var tenantName = await db.Set<Tenant>()
            .Where(x => x.TenantId == tenantId)
            .Select(x => x.Name)
            .SingleAsync(ct);
        var modules = await entitlements.EnabledModules(ct);
        var permissions = await EffectiveRoleGrants.ForUser(db, tenantId, current.UserId, modules.ToArray())
            .Select(x => x.Permission).Distinct().OrderBy(x => x).ToListAsync(ct);
        var scopeTypes = await db.Set<M02UserRole>()
            .Where(x => x.UserId == current.UserId)
            .Select(x => x.ScopeType)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);
        var guidedRoles = configuration?.GetSection($"Phase1:GuidedMode:TenantRoles:{tenantId:D}").GetChildren()
            .Select(x => x.Value).OfType<string>().ToArray() ?? [];
        var guided = guidedRoles.Length > 0 && await (
            from assignment in db.Set<M02UserRole>()
            join role in db.Set<M02Role>() on new { assignment.TenantId, assignment.RoleId }
                equals new { role.TenantId, role.RoleId }
            where assignment.UserId == current.UserId && guidedRoles.Contains(role.RoleKey)
            select role.RoleId).AnyAsync(ct);

        return new UserContextDto(
            tenantName,
            current.DisplayName,
            current.Email,
            permissions,
            scopeTypes,
            modules, $"{tenantId:N}.{current.UserId:N}", guided);
    }

    public Task<bool> UserExists(Guid userId, CancellationToken ct) =>
        db.Set<M02User>().AnyAsync(x => x.UserId == userId, ct);

    public async Task<RolesCatalogDto> GetRoles(CancellationToken ct)
    {
        var roles = await db.Set<M02Role>().OrderBy(x => x.Name).ToListAsync(ct);
        var permissions = await db.Set<M02RolePermission>().ToListAsync(ct);
        var catalog = await db.Set<M02PermissionCatalog>().OrderBy(x => x.Module).ThenBy(x => x.Action).ToListAsync(ct);
        return new RolesCatalogDto(
            catalog,
            roles.Select(role => new RoleListItemDto(
                role.RoleId,
                role.RoleKey,
                role.Name,
                role.Description,
                role.IsSystem,
                role.ClonedFromRoleId,
                role.Version,
                permissions.Where(x => x.RoleId == role.RoleId).Select(x => x.PermissionCode).ToList())).ToList());
    }

    public async Task<IReadOnlyList<ApprovalRuleDto>> GetApprovalRules(bool canViewCost, CancellationToken ct)
    {
        var rules = await db.Set<M02ApprovalRule>().OrderBy(x => x.Name).ToListAsync(ct);
        var levels = await db.Set<M02ApprovalLevel>().OrderBy(x => x.Level).ToListAsync(ct);
        return rules.Select(rule => new ApprovalRuleDto(
            rule.RuleId,
            rule.Name,
            rule.EntityType,
            rule.AmountGreaterThan,
            rule.DiscountPercentGreaterThan,
            canViewCost ? rule.MarginPercentBelow : null,
            rule.CreditStatus,
            rule.Enabled,
            rule.Version,
            levels.Where(level => level.RuleId == rule.RuleId).ToList())).ToList();
    }

    public async Task<OwnApprovalDto?> GetOwnApproval(Guid userId, Guid requestId, CancellationToken ct)
    {
        var request = await db.Set<M02ApprovalRequest>().AsNoTracking()
            .Where(x => x.RequestId == requestId && x.RequesterUserId == userId)
            .Select(x => new { x.BranchId, x.PlantId, x.SourceType, x.Status, x.CurrentLevel, x.CreatedAt, x.DueAt })
            .SingleOrDefaultAsync(ct);
        if (request is null ||
            !await access.CanAccess(userId, "approvals.view", request.BranchId, request.PlantId, userId, ct))
            return null;

        return new OwnApprovalDto(request.SourceType, request.Status, request.CurrentLevel, request.CreatedAt, request.DueAt);
    }

    public async Task<IReadOnlyList<ApprovalInboxItemDto>> GetApprovalInbox(M02User current, CancellationToken ct)
    {
        var requests = await db.Set<M02ApprovalRequest>()
            .Where(x => x.Status == "Pending").OrderBy(x => x.DueAt).ToListAsync(ct);
        var levels = await db.Set<M02ApprovalLevel>().ToListAsync(ct);
        var taskAssignments = await db.Set<M02ApprovalTaskAssignment>().ToListAsync(ct);
        var roles = await db.Set<M02UserRole>().Where(x => x.UserId == current.UserId)
            .Select(x => x.RoleId).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        var delegations = await db.Set<M02Delegation>().Where(x => x.DelegateUserId == current.UserId &&
            x.RevokedAt == null && x.StartsAt <= now && x.EndsAt > now)
            .ToListAsync(ct);
        var delegatedBy = delegations.Select(x => x.DelegatorUserId).Distinct().ToArray();
        var activeDelegators = await db.Set<M02User>()
            .Where(x => delegatedBy.Contains(x.UserId) && x.Status == "Active")
            .Select(x => x.UserId).ToListAsync(ct);
        var delegatedRoleAssignments = await db.Set<M02UserRole>()
            .Where(x => activeDelegators.Contains(x.UserId))
            .Select(x => new { x.UserId, x.RoleId }).ToListAsync(ct);
        var decisions = await db.Set<M02ApprovalDecision>().OrderByDescending(x => x.At).ToListAsync(ct);

        var visible = new List<M02ApprovalRequest>();
        var costVisibility = new Dictionary<Guid, bool>();
        foreach (var request in requests)
        {
            if (request.RequesterUserId == current.UserId)
                continue;
            var level = levels.SingleOrDefault(x => x.RuleId == request.RuleId && x.Level == request.CurrentLevel);
            if (level is null)
                continue;
            var taskAssignment = taskAssignments.SingleOrDefault(x =>
                x.RequestId == request.RequestId && x.Level == request.CurrentLevel);
            var originalAssignment = taskAssignment is not null
                ? taskAssignment.ApproverUserId == current.UserId
                : level.ApproverUserId == current.UserId ||
                  level.ApproverRoleId.HasValue && roles.Contains(level.ApproverRoleId.Value);
            var escalatedAssignment = request.EscalatedAt.HasValue &&
                (level.EscalationUserId == current.UserId ||
                 level.EscalationRoleId.HasValue && roles.Contains(level.EscalationRoleId.Value));
            var delegatedApprover = taskAssignment?.ApproverUserId ?? level.ApproverUserId;
            var delegatedRole = taskAssignment is null ? level.ApproverRoleId : null;
            var delegatedAssignment = delegations.Any(d => activeDelegators.Contains(d.DelegatorUserId) &&
                (d.DelegatorUserId == delegatedApprover ||
                 delegatedRole.HasValue && delegatedRoleAssignments.Any(r =>
                     r.UserId == d.DelegatorUserId && r.RoleId == delegatedRole)));
            var escalatedDelegation = request.EscalatedAt.HasValue &&
                delegations.Any(d => activeDelegators.Contains(d.DelegatorUserId) &&
                    (d.DelegatorUserId == level.EscalationUserId ||
                     level.EscalationRoleId.HasValue && delegatedRoleAssignments.Any(r =>
                         r.UserId == d.DelegatorUserId && r.RoleId == level.EscalationRoleId)));
            if (!(originalAssignment || escalatedAssignment || delegatedAssignment || escalatedDelegation))
                continue;
            if (!await access.CanAccess(current.UserId, "approvals.view",
                    request.BranchId, request.PlantId, request.OwnerUserId, ct))
                continue;
            visible.Add(request);
            costVisibility[request.RequestId] = await access.CanAccess(current.UserId, "global.view_cost",
                request.BranchId, request.PlantId, request.OwnerUserId, ct);
        }

        return visible.Select(request => new ApprovalInboxItemDto(
            request.RequestId,
            request.SourceType,
            request.SourceId,
            request.RequesterUserId,
            request.BranchId,
            request.Status,
            request.CurrentLevel,
            costVisibility[request.RequestId] ? request.Amount : null,
            costVisibility[request.RequestId] ? request.MarginPercent : null,
            request.DiscountPercent,
            request.CreditStatus,
            request.DueAt,
            request.CreatedAt,
            costVisibility[request.RequestId]
                ? request.Snapshot
                : IdentityAccessAuditHelper.RedactFinancial(request.Snapshot),
            decisions.Where(x => x.RequestId == request.RequestId).ToList())).ToList();
    }

    public async Task<IReadOnlyList<M02Notification>> GetNotifications(Guid userId, CancellationToken ct) =>
        await db.Set<M02Notification>()
            .Where(x => x.RecipientUserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<M02Delegation>> GetDelegations(Guid userId, CancellationToken ct) =>
        await db.Set<M02Delegation>()
            .Where(x => x.DelegatorUserId == userId || x.DelegateUserId == userId)
            .OrderByDescending(x => x.StartsAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<M02AuditEvent>> GetAuditEvents(
        Guid? userId,
        string? entity,
        string? action,
        DateTimeOffset? from,
        DateTimeOffset? to,
        bool canViewCost,
        int maxRows,
        CancellationToken ct)
    {
        var query = db.Set<M02AuditEvent>().AsNoTracking();
        if (userId.HasValue) query = query.Where(x => x.ActorUserId == userId);
        if (!string.IsNullOrWhiteSpace(entity)) query = query.Where(x => x.EntityType == entity);
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(x => x.Action == action);
        if (from.HasValue) query = query.Where(x => x.At >= from);
        if (to.HasValue) query = query.Where(x => x.At <= to);

        var result = await query.OrderByDescending(x => x.At).Take(maxRows).ToListAsync(ct);
        if (!canViewCost)
        {
            foreach (var item in result)
            {
                item.Before = IdentityAccessAuditHelper.RedactFinancial(item.Before);
                item.After = IdentityAccessAuditHelper.RedactFinancial(item.After);
            }
        }
        return result;
    }

    public async Task<UserProfileDto> GetProfile(M02User user, Guid currentSessionId, CancellationToken ct)
    {
        var sessions = await db.Set<M02AuthSession>()
            .Where(x => x.UserId == user.UserId)
            .OrderByDescending(x => x.LastSeenAt)
            .Select(x => new AuthSessionDto(
                x.SessionId.ToString("D"),
                x.IpAddress,
                x.Device,
                x.CreatedAt,
                x.LastSeenAt,
                x.ExpiresAt,
                x.SessionId == currentSessionId))
            .ToListAsync(ct);

        return new UserProfileDto(
            user.UserId,
            user.Email,
            user.Mobile,
            user.DisplayName,
            user.Status,
            sessions);
    }

    public async Task<IReadOnlyList<AuthSessionDto>> GetActiveSessions(
        Guid userId,
        Guid currentSessionId,
        int idleMinutes,
        CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Set<M02AuthSession>()
            .Where(x => x.UserId == userId && x.RevokedAt == null &&
                        x.ExpiresAt > now && x.LastSeenAt > now.AddMinutes(-idleMinutes))
            .OrderByDescending(x => x.LastSeenAt)
            .Select(x => new AuthSessionDto(
                x.SessionId.ToString("D"),
                x.IpAddress,
                x.Device,
                x.CreatedAt,
                x.LastSeenAt,
                x.ExpiresAt,
                x.SessionId == currentSessionId))
            .ToListAsync(ct);
    }
}
