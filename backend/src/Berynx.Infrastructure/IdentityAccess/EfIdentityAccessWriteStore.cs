using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.IdentityAccess;

public sealed class EfIdentityAccessWriteStore(
    BerynxDbContext db,
    IM02Access access,
    UserManager<M02IdentityUser> identityUsers,
    ITenantEntitlementService entitlements,
    IEnumerable<IM02TaskReassignmentProvider> taskProviders) : IIdentityAccessWriteStore
{
    public async Task<ApplicationResult> UpdateSecurityPolicy(
        Guid tenantId, M02User actor, SecurityPolicyWrite request, CancellationToken ct)
    {
        var row = await db.Set<Tenant>().SingleAsync(x => x.TenantId == tenantId, ct);
        if (row.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Tenant settings changed. Reload before saving." });
        var setup = OnboardingStore.Decode(row);
        var before = new
        {
            setup.Security.RequireMfaForTenantAdmins,
            setup.Security.RequireMfaForAccounts
        };
        setup.Security.RequireMfaForTenantAdmins = request.RequireMfaForTenantAdmins;
        setup.Security.RequireMfaForAccounts = request.RequireMfaForAccounts;
        row.Configuration = OnboardingStore.Encode(setup);
        row.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Tenant MFA policy changed", "Tenant",
            tenantId, before, setup.Security);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new SecurityPolicyDto(
            setup.Security.RequireMfaForTenantAdmins,
            setup.Security.RequireMfaForAccounts,
            row.Version));
    }

    public async Task<InviteUserResult> InviteUser(
        Guid tenantId, M02User actor, InviteRequest request, CancellationToken ct)
    {
        var grants = await ResolveGrants(request.Roles, tenantId, ct);
        await EnsureCanAssignRoles(actor.UserId, grants, ct);
        if (await db.Set<M02User>().AnyAsync(x => x.Email == request.Email, ct))
            throw new ValidationException(
                "This account already has a membership in this tenant. Manage the existing user instead.");
        await entitlements.EnsureInviteCapacity(ct);
        var identity = await identityUsers.FindByEmailAsync(request.Email!);
        if (identity is null)
        {
            identity = new M02IdentityUser
            {
                UserName = request.Email,
                Email = request.Email,
                LockoutEnabled = true
            };
            var created = await identityUsers.CreateAsync(identity);
            if (!created.Succeeded)
                identity = await identityUsers.FindByEmailAsync(request.Email!);
            if (identity is null)
                throw new ValidationException("Could not create the invited account.");
        }
        if (await db.Set<M02User>().AnyAsync(x => x.IdentityUserId == identity.Id, ct))
            throw new ValidationException(
                "This account already has a membership in this tenant. Manage the existing user instead.");
        var now = DateTimeOffset.UtcNow;
        var user = new M02User
        {
            TenantId = tenantId,
            UserId = Guid.NewGuid(),
            IdentityUserId = identity.Id,
            ProviderSubject = identity.Id.ToString("D"),
            Email = request.Email,
            Mobile = request.Mobile,
            DisplayName = request.DisplayName.Trim(),
            Status = "Invited",
            InvitationDeliveryId = Guid.NewGuid(),
            InviteExpiresAt = M02Rules.InvitationExpiry(now),
            InvitationAvailableAt = now,
            Version = 1
        };
        db.Add(user);
        foreach (var grant in grants)
        {
            db.Add(new M02UserRole
            {
                TenantId = tenantId,
                AssignmentId = Guid.NewGuid(),
                UserId = user.UserId,
                RoleId = grant.RoleId,
                ScopeType = grant.ScopeType,
                ScopeId = grant.ScopeId,
                AssignedAt = now,
                AssignedBy = actor.ProviderSubject ?? actor.UserId.ToString()
            });
        }
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Invite", "User", user.UserId, null,
            new { user.Email, user.Mobile, user.DisplayName, user.Status, roles = request.Roles });
        await db.SaveChangesAsync(ct);
        return new InviteUserResult(user.UserId, user.InviteExpiresAt);
    }

    public async Task ResendInvitation(Guid tenantId, M02User actor, Guid userId, CancellationToken ct)
    {
        var user = await db.Set<M02User>().SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new KeyNotFoundException();
        if (user.Status != "Invited")
            throw new ValidationException("Only pending invitations can be resent.");
        var before = IdentityAccessAuditHelper.UserSnapshot(user);
        user.InvitationDeliveryId = Guid.NewGuid();
        user.InvitationDeliveredAt = null;
        user.InviteExpiresAt = M02Rules.InvitationExpiry(DateTimeOffset.UtcNow);
        user.InvitationAttempts = 0;
        user.InvitationAvailableAt = DateTimeOffset.UtcNow;
        user.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Invitation resent", "User", userId,
            before, IdentityAccessAuditHelper.UserSnapshot(user));
        await db.SaveChangesAsync(ct);
    }

    public async Task<UserVersionResult> UpdateUserRoles(
        Guid tenantId, M02User actor, Guid userId, UserRolesRequest request, CancellationToken ct)
    {
        var user = await db.Set<M02User>().SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new KeyNotFoundException();
        if (user.Version != request.Version)
            throw new DbUpdateConcurrencyException();
        if (user.Status is "Revoked")
            throw new ValidationException("A revoked user cannot be reassigned.");
        var desired = await ResolveGrants(request.Roles, tenantId, ct);
        await EnsureCanAssignRoles(actor.UserId, desired, ct);
        var existing = await db.Set<M02UserRole>().Where(x => x.UserId == userId).ToListAsync(ct);
        var before = existing.Select(x => new { x.RoleId, x.ScopeType, x.ScopeId }).ToArray();
        var retained = new List<M02UserRole>();
        foreach (var grant in desired)
        {
            var match = existing.FirstOrDefault(x => x.RoleId == grant.RoleId &&
                x.ScopeType == grant.ScopeType && x.ScopeId == grant.ScopeId);
            if (match is not null)
                retained.Add(match);
            else
                db.Add(new M02UserRole
                {
                    TenantId = tenantId,
                    AssignmentId = Guid.NewGuid(),
                    UserId = userId,
                    RoleId = grant.RoleId,
                    ScopeType = grant.ScopeType,
                    ScopeId = grant.ScopeId,
                    AssignedAt = DateTimeOffset.UtcNow,
                    AssignedBy = actor.ProviderSubject ?? actor.UserId.ToString()
                });
        }
        var remove = existing.Except(retained).ToList();
        db.RemoveRange(remove);
        user.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "User roles changed", "User", userId,
            before, desired.Select(x => new { x.RoleId, x.ScopeType, x.ScopeId }));
        await db.SaveChangesAsync(ct);
        return new UserVersionResult(user.UserId, user.Version);
    }

    public async Task RevokeInvitation(Guid tenantId, M02User actor, Guid userId, CancellationToken ct)
    {
        var user = await db.Set<M02User>().SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new KeyNotFoundException();
        if (user.Status != "Invited")
            throw new ValidationException("Only pending invitations can be revoked.");
        var before = IdentityAccessAuditHelper.UserSnapshot(user);
        user.Status = "Revoked";
        user.InvitationDeliveryId = null;
        user.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Invitation revoked", "User", userId,
            before, IdentityAccessAuditHelper.UserSnapshot(user));
        await db.SaveChangesAsync(ct);
    }

    public async Task DeactivateUser(
        Guid tenantId, M02User actor, Guid userId, UserDeactivationRequest request, CancellationToken ct)
    {
        var user = await db.Set<M02User>().SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new KeyNotFoundException();
        if (user.Status != "Active")
            throw new ValidationException("Only active users can be deactivated.");
        if (user.Version != request.Version)
            throw new DbUpdateConcurrencyException();
        var before = IdentityAccessAuditHelper.UserSnapshot(user);
        var openTasks = new List<M02OpenTask>();
        foreach (var taskProvider in taskProviders)
            openTasks.AddRange(await taskProvider.OpenTasks(userId, ct));
        if (request.Reassignments is null)
            throw new ValidationException(
                "Assign every open task exactly once before deactivating this user.");
        var assignmentKeys = request.Reassignments.Select(x => $"{x.Provider}|{x.TaskId}")
            .ToHashSet(StringComparer.Ordinal);
        if (openTasks.Any(x => !assignmentKeys.Contains($"{x.Provider}|{x.TaskId}")) ||
            request.Reassignments.Any(x => !openTasks.Any(t => t.Provider == x.Provider && t.TaskId == x.TaskId)) ||
            assignmentKeys.Count != request.Reassignments.Length)
            throw new ValidationException(
                "Assign every open task exactly once before deactivating this user.");
        foreach (var assignment in request.Reassignments)
        {
            if (!await db.Set<M02User>().AnyAsync(x => x.UserId == assignment.NewOwnerUserId &&
                    x.Status == "Active", ct))
                throw new ValidationException(
                    "Choose an active user in this tenant for every reassignment.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var taskProvider in taskProviders)
            await taskProvider.Reassign(userId, request.Reassignments.Where(x => x.Provider == taskProvider.Provider)
                .ToArray(), ct);
        user.Status = "Inactive";
        user.DeactivatedAt = DateTimeOffset.UtcNow;
        user.Version++;
        var revokedAt = DateTimeOffset.UtcNow;
        foreach (var session in await db.Set<M02AuthSession>()
                     .Where(x => x.UserId == userId && x.RevokedAt == null).ToListAsync(ct))
        {
            session.RevokedAt = revokedAt;
            foreach (var token in await db.Set<M02RefreshToken>()
                         .Where(x => x.SessionId == session.SessionId && x.RevokedAt == null)
                         .ToListAsync(ct))
                token.RevokedAt = revokedAt;
        }
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "User deactivated", "User", userId,
            before, IdentityAccessAuditHelper.UserSnapshot(user),
            JsonSerializer.Serialize(request.Reassignments));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task ActivateUser(Guid tenantId, M02User actor, Guid userId, CancellationToken ct)
    {
        var user = await db.Set<M02User>().SingleOrDefaultAsync(x => x.UserId == userId, ct)
            ?? throw new KeyNotFoundException();
        if (user.Status != "Inactive")
            throw new ValidationException("Only inactive users can be activated.");
        var before = IdentityAccessAuditHelper.UserSnapshot(user);
        user.Status = "Active";
        user.DeactivatedAt = null;
        user.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "User activated", "User", userId,
            before, IdentityAccessAuditHelper.UserSnapshot(user));
        await db.SaveChangesAsync(ct);
    }

    public async Task<RoleVersionResult> CreateRole(
        Guid tenantId, M02User actor, RoleWrite request, CancellationToken ct)
    {
        var role = new M02Role
        {
            TenantId = tenantId,
            RoleId = Guid.NewGuid(),
            RoleKey = "custom-" + Guid.NewGuid().ToString("N"),
            Name = request.Name.Trim(),
            Description = request.Description.Trim(),
            IsSystem = false,
            Version = 1
        };
        var catalog = await db.Set<M02PermissionCatalog>()
            .Where(x => request.Permissions.Contains(x.PermissionCode))
            .Select(x => x.PermissionCode)
            .ToListAsync(ct);
        if (catalog.Count != request.Permissions.Distinct().Count())
            throw new ValidationException("A permission is not in the server catalog.");
        await EnsureCanGrantPermissions(actor.UserId, catalog, ct);
        db.Add(role);
        AddPermissions(tenantId, role.RoleId, catalog);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Role created", "Role", role.RoleId, null,
            new { role.Name, permissions = catalog });
        await db.SaveChangesAsync(ct);
        return new RoleVersionResult(role.RoleId, role.Version);
    }

    public async Task<RoleVersionResult> CloneRole(
        Guid tenantId, M02User actor, Guid sourceRoleId, RoleWrite request, CancellationToken ct)
    {
        var source = await db.Set<M02Role>().SingleOrDefaultAsync(x => x.RoleId == sourceRoleId, ct)
            ?? throw new KeyNotFoundException();
        var permissions = await db.Set<M02RolePermission>()
            .Where(x => x.RoleId == sourceRoleId)
            .Select(x => x.PermissionCode)
            .ToArrayAsync(ct);
        await EnsureCanGrantPermissions(actor.UserId, permissions, ct);
        var clone = new M02Role
        {
            TenantId = tenantId,
            RoleId = Guid.NewGuid(),
            RoleKey = "custom-" + Guid.NewGuid().ToString("N"),
            Name = string.IsNullOrWhiteSpace(request.Name) ? source.Name + " copy" : request.Name.Trim(),
            Description = request.Description ?? source.Description,
            IsSystem = false,
            ClonedFromRoleId = source.RoleId,
            Version = 1
        };
        db.Add(clone);
        AddPermissions(tenantId, clone.RoleId, permissions);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Role cloned", "Role", clone.RoleId, null,
            new { source.RoleId, clone.Name, permissions });
        await db.SaveChangesAsync(ct);
        return new RoleVersionResult(clone.RoleId, clone.Version);
    }

    public async Task<RoleVersionResult> UpdateRole(
        Guid tenantId, M02User actor, Guid roleId, RoleWrite request, CancellationToken ct)
    {
        var role = await db.Set<M02Role>().SingleOrDefaultAsync(x => x.RoleId == roleId, ct)
            ?? throw new KeyNotFoundException();
        if (role.IsSystem)
            throw new ValidationException("Clone system roles before editing.");
        if (role.Version != request.Version)
            throw new DbUpdateConcurrencyException();
        var permissions = await db.Set<M02PermissionCatalog>()
            .Where(x => request.Permissions.Contains(x.PermissionCode))
            .Select(x => x.PermissionCode)
            .ToListAsync(ct);
        if (permissions.Count != request.Permissions.Distinct().Count())
            throw new ValidationException("A permission is not in the server catalog.");
        var before = IdentityAccessAuditHelper.RoleSnapshot(role, await db.Set<M02RolePermission>()
            .Where(x => x.RoleId == roleId).Select(x => x.PermissionCode).ToArrayAsync(ct));
        await EnsureCanGrantPermissions(actor.UserId, permissions, ct);
        role.Name = request.Name.Trim();
        role.Description = request.Description.Trim();
        role.Version++;
        var old = await db.Set<M02RolePermission>().Where(x => x.RoleId == roleId).ToListAsync(ct);
        db.RemoveRange(old);
        AddPermissions(tenantId, roleId, permissions);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Role permissions changed", "Role", roleId, before,
            IdentityAccessAuditHelper.RoleSnapshot(role, permissions));
        await db.SaveChangesAsync(ct);
        return new RoleVersionResult(role.RoleId, role.Version);
    }

    public async Task DeleteRole(Guid tenantId, M02User actor, Guid roleId, long version, CancellationToken ct)
    {
        var role = await db.Set<M02Role>().SingleOrDefaultAsync(x => x.RoleId == roleId, ct)
            ?? throw new KeyNotFoundException();
        if (role.IsSystem)
            throw new ValidationException("System roles cannot be deleted.");
        if (role.Version != version)
            throw new DbUpdateConcurrencyException();
        if (await db.Set<M02UserRole>().AnyAsync(x => x.RoleId == roleId, ct) ||
            await db.Set<M02ApprovalLevel>().AnyAsync(x =>
                x.ApproverRoleId == roleId || x.EscalationRoleId == roleId, ct) ||
            await db.Set<M02Role>().AnyAsync(x => x.ClonedFromRoleId == roleId, ct))
            throw new ValidationException(
                "An assigned, approval-referenced or cloned role cannot be deleted.");
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Role deleted", "Role", roleId,
            IdentityAccessAuditHelper.RoleSnapshot(role, []), null);
        db.Remove(role);
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApprovalRuleVersionResult> CreateApprovalRule(
        Guid tenantId, M02User actor, RuleWrite request, bool canViewCost, CancellationToken ct)
    {
        var rule = new M02ApprovalRule
        {
            TenantId = tenantId,
            RuleId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            EntityType = request.EntityType.Trim(),
            AmountGreaterThan = request.AmountGreaterThan,
            DiscountPercentGreaterThan = request.DiscountPercentGreaterThan,
            MarginPercentBelow = request.MarginPercentBelow,
            CreditStatus = request.CreditStatus?.Trim(),
            Enabled = request.Enabled,
            Version = 1
        };
        db.Add(rule);
        AddLevels(tenantId, rule.RuleId, request.Levels);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Approval rule created", "ApprovalRule",
            rule.RuleId, null, request);
        await db.SaveChangesAsync(ct);
        return new ApprovalRuleVersionResult(rule.RuleId, rule.Version);
    }

    public async Task<ApprovalRuleVersionResult> UpdateApprovalRule(
        Guid tenantId, M02User actor, Guid ruleId, RuleWrite request, bool canViewCost, CancellationToken ct)
    {
        var rule = await db.Set<M02ApprovalRule>().SingleOrDefaultAsync(x => x.RuleId == ruleId, ct)
            ?? throw new KeyNotFoundException();
        if (rule.Version != request.Version)
            throw new DbUpdateConcurrencyException();
        if (await db.Set<M02ApprovalRequest>().AnyAsync(x =>
                x.RuleId == ruleId && x.Status == "Pending", ct))
            throw new ValidationException(
                "A rule with pending requests cannot be edited; finish those approvals first.");
        var before = JsonSerializer.Serialize(rule, IdentityAccessAuditHelper.Json);
        rule.Name = request.Name.Trim();
        rule.EntityType = request.EntityType.Trim();
        rule.AmountGreaterThan = request.AmountGreaterThan;
        rule.DiscountPercentGreaterThan = request.DiscountPercentGreaterThan;
        if (canViewCost)
            rule.MarginPercentBelow = request.MarginPercentBelow;
        rule.CreditStatus = request.CreditStatus?.Trim();
        rule.Enabled = request.Enabled;
        rule.Version++;
        var oldLevels = await db.Set<M02ApprovalLevel>().Where(x => x.RuleId == ruleId).ToListAsync(ct);
        db.RemoveRange(oldLevels);
        AddLevels(tenantId, ruleId, request.Levels);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Approval rule changed", "ApprovalRule",
            ruleId, before, request);
        await db.SaveChangesAsync(ct);
        return new ApprovalRuleVersionResult(rule.RuleId, rule.Version);
    }

    public async Task DeleteApprovalRule(
        Guid tenantId, M02User actor, Guid ruleId, long version, CancellationToken ct)
    {
        var rule = await db.Set<M02ApprovalRule>().SingleOrDefaultAsync(x => x.RuleId == ruleId, ct)
            ?? throw new KeyNotFoundException();
        if (rule.Version != version)
            throw new DbUpdateConcurrencyException();
        if (await db.Set<M02ApprovalRequest>().AnyAsync(x => x.RuleId == ruleId, ct))
            throw new ValidationException(
                "A rule with approval history cannot be deleted; disable it instead.");
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Approval rule deleted", "ApprovalRule", ruleId,
            JsonSerializer.Serialize(rule, IdentityAccessAuditHelper.Json), null);
        db.Remove(rule);
        await db.SaveChangesAsync(ct);
    }

    public async Task MarkNotificationRead(Guid userId, Guid notificationId, CancellationToken ct)
    {
        var notification = await db.Set<M02Notification>().SingleOrDefaultAsync(x =>
            x.NotificationId == notificationId && x.RecipientUserId == userId, ct)
            ?? throw new KeyNotFoundException();
        notification.ReadAt ??= DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    public async Task<ApprovalDecisionResult> DecideApproval(
        Guid tenantId, M02User actor, Guid approvalId, ApprovalDecisionRequest request, CancellationToken ct)
    {
        var approval = await db.Set<M02ApprovalRequest>().SingleOrDefaultAsync(x => x.RequestId == approvalId, ct)
            ?? throw new KeyNotFoundException();
        if (approval.Version != request.Version || approval.Status != "Pending")
            throw new DbUpdateConcurrencyException();
        M02Rules.ValidateDecision(approval.RequesterUserId, actor.UserId, request.Decision, request.Comment);
        var level = await db.Set<M02ApprovalLevel>().SingleAsync(x =>
            x.RuleId == approval.RuleId && x.Level == approval.CurrentLevel, ct);
        var taskAssignment = await db.Set<M02ApprovalTaskAssignment>().SingleOrDefaultAsync(x =>
            x.RequestId == approval.RequestId && x.Level == approval.CurrentLevel, ct);
        var direct = taskAssignment is not null
            ? taskAssignment.ApproverUserId == actor.UserId
            : level.ApproverUserId == actor.UserId;
        if (taskAssignment is null && !direct && level.ApproverRoleId.HasValue)
            direct = await db.Set<M02UserRole>().AnyAsync(x =>
                x.UserId == actor.UserId && x.RoleId == level.ApproverRoleId, ct);
        if (!direct && approval.EscalatedAt.HasValue)
        {
            direct = level.EscalationUserId == actor.UserId;
            if (!direct && level.EscalationRoleId.HasValue)
                direct = await db.Set<M02UserRole>().AnyAsync(x =>
                    x.UserId == actor.UserId && x.RoleId == level.EscalationRoleId, ct);
        }
        var delegated = false;
        if (!direct)
        {
            var nowCheck = DateTimeOffset.UtcNow;
            var delegation = db.Set<M02Delegation>().Where(x =>
                x.DelegateUserId == actor.UserId && x.RevokedAt == null &&
                x.StartsAt <= nowCheck && x.EndsAt > nowCheck &&
                db.Set<M02User>().Any(u => u.UserId == x.DelegatorUserId && u.Status == "Active"));
            delegated = taskAssignment is null
                ? await delegation.AnyAsync(x =>
                    x.DelegatorUserId == level.ApproverUserId ||
                    level.ApproverRoleId.HasValue && db.Set<M02UserRole>().Any(r =>
                        r.UserId == x.DelegatorUserId && r.RoleId == level.ApproverRoleId) ||
                    approval.EscalatedAt.HasValue && x.DelegatorUserId == level.EscalationUserId ||
                    approval.EscalatedAt.HasValue && level.EscalationRoleId.HasValue &&
                    db.Set<M02UserRole>().Any(r =>
                        r.UserId == x.DelegatorUserId && r.RoleId == level.EscalationRoleId), ct)
                : await delegation.AnyAsync(x =>
                    x.DelegatorUserId == taskAssignment.ApproverUserId ||
                    approval.EscalatedAt.HasValue && x.DelegatorUserId == level.EscalationUserId ||
                    approval.EscalatedAt.HasValue && level.EscalationRoleId.HasValue &&
                    db.Set<M02UserRole>().Any(r =>
                        r.UserId == x.DelegatorUserId && r.RoleId == level.EscalationRoleId), ct);
        }
        if (!direct && !delegated)
            throw new UnauthorizedAccessException("This approval is not assigned to the current user.");
        var withinScope = await access.CanAccess(actor.UserId, "approvals.approve",
            approval.BranchId, approval.PlantId, approval.OwnerUserId, ct);
        var hasApprovalPermission = await access.HasPermission(actor.UserId, "approvals.approve", ct);
        if (delegated)
            M02Rules.ValidateDelegatedApproval(hasApprovalPermission, withinScope);
        else if (!withinScope)
            throw new UnauthorizedAccessException("The current user is outside the approval scope.");

        var before = JsonSerializer.Serialize(
            new { approval.Status, approval.CurrentLevel, approval.Version },
            IdentityAccessAuditHelper.Json);
        var now = DateTimeOffset.UtcNow;
        db.Add(new M02ApprovalDecision
        {
            TenantId = tenantId,
            DecisionId = Guid.NewGuid(),
            RequestId = approvalId,
            ActorUserId = actor.UserId,
            Level = approval.CurrentLevel,
            Decision = request.Decision,
            Comment = request.Comment?.Trim(),
            At = now
        });
        if (request.Decision == "Reject")
        {
            approval.Status = "Rejected";
            IdentityAccessAuditHelper.AddNotification(db, tenantId, approval.RequesterUserId,
                "ApprovalRejected", approvalId,
                new { approval.SourceType, comment = request.Comment?.Trim() });
        }
        else
        {
            var next = await db.Set<M02ApprovalLevel>().SingleOrDefaultAsync(x =>
                x.RuleId == approval.RuleId && x.Level == approval.CurrentLevel + 1, ct);
            if (next is null)
            {
                approval.Status = "Approved";
                IdentityAccessAuditHelper.AddNotification(db, tenantId, approval.RequesterUserId,
                    "ApprovalApproved", approvalId,
                    new { approval.SourceType });
            }
            else
            {
                approval.CurrentLevel++;
                approval.DueAt = now.AddMinutes(next.SlaMinutes);
                approval.EscalatedAt = null;
                var candidates = next.ApproverUserId.HasValue
                    ? [next.ApproverUserId.Value]
                    : await db.Set<M02UserRole>().Where(x => x.RoleId == next.ApproverRoleId)
                        .Select(x => x.UserId).Distinct().ToArrayAsync(ct);
                var recipients = new List<Guid>();
                foreach (var recipient in candidates)
                {
                    if (recipient != approval.RequesterUserId &&
                        await access.CanAccess(recipient, "approvals.view", approval.BranchId,
                            approval.PlantId, approval.OwnerUserId, ct) &&
                        await access.CanAccess(recipient, "approvals.approve", approval.BranchId,
                            approval.PlantId, approval.OwnerUserId, ct))
                        recipients.Add(recipient);
                }
                if (recipients.Count == 0)
                    throw new InvalidOperationException(
                        "No active approver has inbox permission for the request data scope.");
                foreach (var recipient in recipients)
                    IdentityAccessAuditHelper.AddNotification(db, tenantId, recipient,
                        "ApprovalRequested", approvalId,
                        new { approval.SourceType, approval.CurrentLevel, approval.DueAt });
            }
        }
        approval.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Approval " + request.Decision,
            "ApprovalRequest", approvalId, before,
            new { approval.Status, approval.CurrentLevel, request.Comment });
        await db.SaveChangesAsync(ct);
        return new ApprovalDecisionResult(approval.Status, approval.CurrentLevel, approval.Version);
    }

    public async Task<M02Delegation> CreateDelegation(
        Guid tenantId, M02User actor, DelegationRequest request, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var delegateUser = await db.Set<M02User>().SingleOrDefaultAsync(x =>
            x.UserId == request.DelegateUserId && x.Status == "Active", ct)
            ?? throw new ValidationException("Choose an active delegate.");
        if (!await access.HasPermission(delegateUser.UserId, "approvals.approve", ct))
            throw new ValidationException(
                "A delegate must already have approval permission; delegation cannot grant it.");
        var delegation = new M02Delegation
        {
            TenantId = tenantId,
            DelegationId = Guid.NewGuid(),
            DelegatorUserId = actor.UserId,
            DelegateUserId = delegateUser.UserId,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            CreatedAt = now
        };
        db.Add(delegation);
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Delegation created", "Delegation",
            delegation.DelegationId, null, delegation);
        await db.SaveChangesAsync(ct);
        return delegation;
    }

    public async Task RevokeDelegation(Guid tenantId, M02User actor, Guid delegationId, CancellationToken ct)
    {
        var delegation = await db.Set<M02Delegation>().SingleOrDefaultAsync(x =>
            x.DelegationId == delegationId && x.DelegatorUserId == actor.UserId && x.RevokedAt == null, ct)
            ?? throw new KeyNotFoundException();
        delegation.RevokedAt = DateTimeOffset.UtcNow;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Delegation revoked", "Delegation",
            delegationId, null,
            new { delegation.DelegateUserId, delegation.RevokedAt });
        await db.SaveChangesAsync(ct);
    }

    public async Task<UpdateProfileResult> UpdateProfile(
        Guid tenantId, M02User actor, ProfileWrite request, CancellationToken ct)
    {
        var before = IdentityAccessAuditHelper.UserSnapshot(actor);
        actor.DisplayName = request.DisplayName.Trim();
        actor.Version++;
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, "Profile changed", "User",
            actor.UserId, before, IdentityAccessAuditHelper.UserSnapshot(actor));
        await db.SaveChangesAsync(ct);
        return new UpdateProfileResult(actor.UserId, actor.DisplayName, actor.Version);
    }

    public async Task RecordMfaAudit(Guid tenantId, M02User actor, string action, CancellationToken ct)
    {
        IdentityAccessAuditHelper.Audit(db, tenantId, actor, action, "User",
            actor.UserId, null, new { method = "TOTP" });
        await db.SaveChangesAsync(ct);
    }

    private async Task<List<(Guid RoleId, string ScopeType, Guid? ScopeId)>> ResolveGrants(
        RoleGrant[] grants, Guid tenantId, CancellationToken ct)
    {
        var output = new List<(Guid, string, Guid?)>();
        foreach (var grant in grants)
        {
            M02Rules.ValidateScope(grant.ScopeType, grant.ScopeId);
            var role = await db.Set<M02Role>().SingleOrDefaultAsync(x => x.RoleKey == grant.RoleKey, ct)
                ?? throw new ValidationException("Choose an existing role.");
            if (grant.ScopeType is "Branch" or "Plant")
            {
                var tenant = await db.Set<Tenant>().SingleAsync(x => x.TenantId == tenantId, ct);
                var setup = OnboardingStore.Decode(tenant);
                var valid = grant.ScopeType == "Branch"
                    ? setup.Branches.Any(x => x.Id == grant.ScopeId)
                    : setup.Plants.Any(x => x.Id == grant.ScopeId);
                if (!valid)
                    throw new ValidationException("The selected branch or plant is not in this tenant.");
            }
            output.Add((role.RoleId, grant.ScopeType, grant.ScopeId));
        }
        return output;
    }

    private async Task EnsureCanAssignRoles(
        Guid actorUserId,
        IEnumerable<(Guid RoleId, string ScopeType, Guid? ScopeId)> targetGrants,
        CancellationToken ct)
    {
        var grants = targetGrants.ToArray();
        var roleIds = grants.Select(g => g.RoleId).Distinct().ToArray();
        var permissions = await db.Set<M02RolePermission>()
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => new { x.RoleId, x.PermissionCode }).ToListAsync(ct);
        var allScopeRoles = grants.Where(x => x.ScopeType == "All").Select(x => x.RoleId).ToArray();
        if (await db.Set<M02Role>().AnyAsync(x => allScopeRoles.Contains(x.RoleId) && x.IsSystem && x.RoleKey == "TenantAdmin", ct) &&
            !await db.Set<M02UserRole>().AnyAsync(x => x.UserId == actorUserId && x.ScopeType == "All" &&
                db.Set<M02Role>().Any(role => role.RoleId == x.RoleId && role.TenantId == x.TenantId &&
                    role.IsSystem && role.RoleKey == "TenantAdmin"), ct))
            throw new UnauthorizedAccessException("Only a company-wide Tenant Admin can assign company-wide Tenant Admin access.");
        foreach (var grant in grants)
        {
            Guid? branchId = grant.ScopeType == "Branch" ? grant.ScopeId : null;
            Guid? plantId = grant.ScopeType == "Plant" ? grant.ScopeId : null;
            Guid? ownerId = grant.ScopeType == "Own" ? actorUserId : null;
            foreach (var permission in permissions.Where(x => x.RoleId == grant.RoleId)
                         .Select(x => x.PermissionCode).Distinct(StringComparer.Ordinal))
            {
                if (!await access.CanAccess(actorUserId, permission, branchId, plantId, ownerId, ct))
                    throw new UnauthorizedAccessException("You cannot assign a permission outside your own data scope.");
            }
        }
    }

    private async Task EnsureCanGrantPermissions(
        Guid actorUserId,
        IEnumerable<string> targetPermissions,
        CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var modules = await entitlements.EnabledModules(ct);
        var allowed = await EffectiveRoleGrants.ForUser(db, actor.TenantId, actorUserId, modules.ToArray())
            .Where(grant => grant.ScopeType == "All").Select(grant => grant.Permission).Distinct().ToListAsync(ct);
        if (targetPermissions.Except(allowed, StringComparer.Ordinal).Any())
            throw new UnauthorizedAccessException("You can configure role permissions only when you hold those permissions company-wide.");
    }

    private void AddLevels(Guid tenantId, Guid ruleId, IEnumerable<RuleLevelWrite> levels)
    {
        foreach (var level in levels)
        {
            db.Add(new M02ApprovalLevel
            {
                TenantId = tenantId,
                RuleId = ruleId,
                Level = level.Level,
                ApproverRoleId = level.ApproverRoleId,
                ApproverUserId = level.ApproverUserId,
                SlaMinutes = level.SlaMinutes,
                EscalationRoleId = level.EscalationRoleId,
                EscalationUserId = level.EscalationUserId
            });
        }
    }

    private void AddPermissions(Guid tenantId, Guid roleId, IEnumerable<string> permissions)
    {
        foreach (var permission in permissions.Distinct(StringComparer.Ordinal))
            db.Add(new M02RolePermission { TenantId = tenantId, RoleId = roleId, PermissionCode = permission });
    }
}
