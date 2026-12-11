using System.ComponentModel.DataAnnotations;
using Berynx.Application.Tenancy;

namespace Berynx.Application.IdentityAccess.Commands;

public sealed record CreateApprovalRuleCommand(RuleWrite Request);
public sealed record UpdateApprovalRuleCommand(Guid RuleId, RuleWrite Request);
public sealed record DeleteApprovalRuleCommand(Guid RuleId, long Version);
public sealed record MarkNotificationReadCommand(Guid NotificationId);
public sealed record DecideApprovalCommand(Guid ApprovalId, ApprovalDecisionRequest Request);

public sealed class CreateApprovalRuleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<ApprovalRuleVersionResult> Handle(CreateApprovalRuleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "approvals.create", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        ApprovalRuleValidation.Validate(command.Request);
        var canViewCost = await access.CanAccess(current.UserId, "global.view_cost", null, null, null, ct);
        if (command.Request.MarginPercentBelow.HasValue && !canViewCost)
            throw new UnauthorizedAccessException("Cost and margin permission is required for margin rules.");
        return await writeStore.CreateApprovalRule(tenant.TenantId, current, command.Request, canViewCost, ct);
    }
}

public sealed class UpdateApprovalRuleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<ApprovalRuleVersionResult> Handle(UpdateApprovalRuleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "approvals.edit", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        ApprovalRuleValidation.Validate(command.Request);
        var canViewCost = await access.CanAccess(current.UserId, "global.view_cost", null, null, null, ct);
        if (command.Request.MarginPercentBelow.HasValue && !canViewCost)
            throw new UnauthorizedAccessException("Cost and margin permission is required for margin rules.");
        return await writeStore.UpdateApprovalRule(tenant.TenantId, current, command.RuleId, command.Request, canViewCost, ct);
    }
}

public sealed class DeleteApprovalRuleHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(DeleteApprovalRuleCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        if (!await access.CanAccess(current.UserId, "approvals.cancel", null, null, null, ct))
            throw new UnauthorizedAccessException("Tenant-wide access is required for this operation.");
        await writeStore.DeleteApprovalRule(tenant.TenantId, current, command.RuleId, command.Version, ct);
    }
}

public sealed class MarkNotificationReadHandler(IM02Access access, IIdentityAccessWriteStore writeStore)
{
    public async Task Handle(MarkNotificationReadCommand command, CancellationToken ct)
    {
        var current = await access.CurrentUser(ct);
        await writeStore.MarkNotificationRead(current.UserId, command.NotificationId, ct);
    }
}

public sealed class DecideApprovalHandler(
    IM02Access access,
    ICurrentTenantContext tenant,
    IIdentityAccessWriteStore writeStore)
{
    public async Task<ApprovalDecisionResult> Handle(DecideApprovalCommand command, CancellationToken ct)
    {
        await access.Require("approvals.approve", ct);
        var current = await access.CurrentUser(ct);
        return await writeStore.DecideApproval(tenant.TenantId, current, command.ApprovalId, command.Request, ct);
    }
}

internal static class ApprovalRuleValidation
{
    internal static void Validate(RuleWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 120 ||
            string.IsNullOrWhiteSpace(request.EntityType) || request.EntityType.Trim().Length > 80 ||
            request.AmountGreaterThan < 0 || request.DiscountPercentGreaterThan is < 0 or > 100 ||
            request.MarginPercentBelow is < 0 or > 100 ||
            !request.AmountGreaterThan.HasValue && !request.DiscountPercentGreaterThan.HasValue &&
            !request.MarginPercentBelow.HasValue && string.IsNullOrWhiteSpace(request.CreditStatus) ||
            request.Levels is null || request.Levels.Length == 0 ||
            request.Levels.Select(x => x.Level).Order().Where((level, index) => level != index + 1).Any())
            throw new ValidationException("Rules need a condition and contiguous approval levels beginning at one.");
        foreach (var level in request.Levels)
        {
            if (level.SlaMinutes < 1 ||
                (level.ApproverRoleId.HasValue == level.ApproverUserId.HasValue) ||
                (level.EscalationRoleId.HasValue && level.EscalationUserId.HasValue))
                throw new ValidationException(
                    "Each level needs one approver, an SLA and at most one escalation target.");
        }
    }
}
