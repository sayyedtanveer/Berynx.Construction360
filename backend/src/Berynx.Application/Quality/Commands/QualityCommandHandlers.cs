using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Quality.Policies;

namespace Berynx.Application.Quality.Commands;

public sealed record CreateQualitySampleCommand(M19CreateSampleRequest Request);
public sealed record RecordQualityTestCommand(Guid SampleId, int AgeDays, M19RecordTestRequest Request);
public sealed record SaveQualityCriteriaCommand(M19SaveCriteriaRequest Request);
public sealed record CreateDisputeCommand(M19CreateDisputeRequest Request);
public sealed record ChangeDisputeStatusCommand(Guid DisputeId, M19ChangeDisputeRequest Request);
public sealed record ResolveDisputeWithCreditCommand(Guid DisputeId, M19ResolveWithCreditRequest Request);
public sealed record ResolveDisputeWithReplacementCommand(Guid DisputeId, M19ResolveWithReplacementRequest Request);
public sealed record UpdateSampleTracingCommand(Guid SampleId, M19UpdateSampleTracingRequest Request);
public sealed record AddDisputeEvidenceCommand(Guid DisputeId, Guid DocumentId);
public sealed record RefreshQualityRemindersCommand;

public sealed class QualityCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IQualityWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateQualitySampleCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.create", ct);
        if (command.Request.IdempotencyKey == Guid.Empty)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["idempotencyKey"] = ["A client-generated request key is required."]
            });
        return await writeStore.CreateSampleAsync(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(RecordQualityTestCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.result", ct);
        var request = command.Request;
        if (request.StrengthMpa < 0 || request.StrengthMpa > 1000 || request.TestedAt > DateTimeOffset.UtcNow.AddMinutes(5))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["result"] = ["Enter a valid non-negative result and test date."]
            });
        return await writeStore.RecordTestAsync(tenant.TenantId, actor.UserId, command.SampleId, command.AgeDays, request, ct);
    }

    public async Task<ApplicationResult> Handle(SaveQualityCriteriaCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.criteria.manage", ct);
        var request = command.Request;
        var type = QualityPolicy.NormalizeMaterialType(request.MaterialType);
        var grade = QualityPolicy.NormalizeGrade(request.Grade);
        var reference = request.StandardReference?.Trim() ?? "";
        var reason = request.ChangeReason?.Trim() ?? "";
        QualityPolicy.ValidateCriteria(type, grade, request.TestAgeDays, request.MinimumStrengthMpa, reference, reason);
        if (request.EffectiveUntil < request.EffectiveFrom)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["effectiveUntil"] = ["End date cannot precede start date."]
            });
        return await writeStore.SaveCriteriaAsync(tenant.TenantId, actor.UserId, request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateDisputeCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.create", ct);
        if (command.Request.IdempotencyKey == Guid.Empty)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["idempotencyKey"] = ["A client-generated request key is required."]
            });
        return await writeStore.CreateDisputeAsync(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(ChangeDisputeStatusCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var status = command.Request.Status?.Trim();
        var permission = status == "Resolved" ? "m19.disputes.resolve" : "m19.disputes.update";
        await access.Require("M19", permission, ct);
        return await writeStore.ChangeDisputeAsync(tenant.TenantId, actor.UserId, command.DisputeId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(AddDisputeEvidenceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.update", ct);
        return await writeStore.AddDisputeEvidenceAsync(tenant.TenantId, actor.UserId, command.DisputeId, command.DocumentId, ct);
    }

    public async Task<ApplicationResult> Handle(ResolveDisputeWithCreditCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.resolve", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.disputes.resolve", ct);
        return await writeStore.ResolveDisputeWithCreditAsync(tenant.TenantId, actor.UserId, command.DisputeId, command.Request, scopes, ct);
    }

    public async Task<ApplicationResult> Handle(ResolveDisputeWithReplacementCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.disputes.resolve", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.disputes.resolve", ct);
        return await writeStore.ResolveDisputeWithReplacementAsync(tenant.TenantId, actor.UserId, command.DisputeId, command.Request, scopes, ct);
    }

    public async Task<ApplicationResult> Handle(UpdateSampleTracingCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.create", ct);
        return await writeStore.UpdateSampleTracingAsync(tenant.TenantId, actor.UserId, command.SampleId, command.Request, ct);
    }

    public async Task<object> Handle(RefreshQualityRemindersCommand _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M19", "m19.samples.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m19.samples.view", ct);
        return await writeStore.RefreshRemindersAsync(tenant.TenantId, actor.UserId, scopes, ct);
    }
}
