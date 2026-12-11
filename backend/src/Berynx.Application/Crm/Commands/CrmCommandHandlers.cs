using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Crm.Policies;

namespace Berynx.Application.Crm.Commands;

public sealed record CreateEnquiryCommand(EnquiryWrite Request);
public sealed record UpdateEnquiryCommand(Guid EnquiryId, EnquiryWrite Request);
public sealed record ChangeEnquiryStatusCommand(Guid EnquiryId, StatusWrite Request);
public sealed record AssignEnquiryCommand(Guid EnquiryId, AssignmentWrite Request);
public sealed record AddEnquiryActivityCommand(Guid EnquiryId, ActivityWrite Request);
public sealed record CompleteFollowUpCommand(Guid FollowUpId, FollowUpWrite Request);
public sealed record CreateAssignmentRuleCommand(AssignmentRuleWrite Request);
public sealed record UpdateAssignmentRuleCommand(Guid RuleId, AssignmentRuleWrite Request);
public sealed record ReassignInactiveEnquiriesCommand(BulkReassignment[] Requests);
public sealed record RefreshSlaNotificationsCommand;
public sealed record ReopenLostEnquiryCommand(Guid EnquiryId, StatusWrite Request);

public sealed class CrmCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    ICrmWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateEnquiryCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.create", ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        EnquiryWorkflowPolicy.ValidateEnquiryInput(
            command.Request.Source, command.Request.Priority, command.Request.ExpectedValue,
            command.Request.Notes, command.Request.NextActionAt, command.Request.Lines?.Length ?? 0);
        if (string.IsNullOrWhiteSpace(command.Request.IdempotencyKey))
            throw new ValidationException("An idempotency key is required.");
        return await writeStore.CreateEnquiry(tenant.TenantId, actor, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(UpdateEnquiryCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.edit", ct);
        EnquiryWorkflowPolicy.ValidateEnquiryInput(
            command.Request.Source, command.Request.Priority, command.Request.ExpectedValue,
            command.Request.Notes, command.Request.NextActionAt, command.Request.Lines?.Length ?? 0);
        return await writeStore.UpdateEnquiry(tenant.TenantId, actor, command.EnquiryId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(ChangeEnquiryStatusCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.edit", ct);
        return await writeStore.ChangeStatus(actor, command.EnquiryId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(AssignEnquiryCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.assign", ct);
        return await writeStore.AssignEnquiry(actor, command.EnquiryId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(AddEnquiryActivityCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.edit", ct);
        return await writeStore.AddActivity(actor, command.EnquiryId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CompleteFollowUpCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.edit", ct);
        return await writeStore.CompleteFollowUp(actor, command.FollowUpId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateAssignmentRuleCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.assign", ct);
        EnquiryWorkflowPolicy.ValidateAssignmentRule(
            command.Request.Source, command.Request.RegionStateCode, command.Request.Priority);
        return await writeStore.CreateAssignmentRule(tenant.TenantId, actor, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(UpdateAssignmentRuleCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.assign", ct);
        EnquiryWorkflowPolicy.ValidateAssignmentRule(
            command.Request.Source, command.Request.RegionStateCode, command.Request.Priority);
        return await writeStore.UpdateAssignmentRule(tenant.TenantId, actor, command.RuleId, command.Request, ct);
    }

    public async Task<object> Handle(ReassignInactiveEnquiriesCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.assign", ct);
        if (command.Requests.Length is 0 or > 500)
            throw new ValidationException("Select between one and 500 enquiries.");
        return await writeStore.ReassignInactive(tenant.TenantId, actor, command.Requests, ct);
    }

    public async Task<object> Handle(RefreshSlaNotificationsCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.assign", ct);
        return await writeStore.RefreshSlaNotifications(tenant.TenantId, actor, ct);
    }

    public async Task<ApplicationResult> Handle(ReopenLostEnquiryCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.edit", ct);
        return await writeStore.ReopenLost(actor, command.EnquiryId, command.Request, ct);
    }
}
