using Berynx.Application.Common;
using Berynx.Domain.Onboarding;

namespace Berynx.Application.Onboarding.Commands;

public sealed record ProvisionTenantCommand(
    M01TenantProvisionRequest Request, string ActorSubject, Guid ActorIdentityId, string ActorEmail, string OriginJson);
public sealed record ChangeLegacyTenantStatusCommand(
    Guid TenantId, Command Command, string ActorSubject, Guid ActorIdentityId, string ActorEmail, string OriginJson);
public sealed record SaveSetupStepCommand(int Step, Command Command, string ActorSubject, string OriginJson);
public sealed record GoLiveCommand(long Version, string ActorSubject, string OriginJson);
public sealed record ExportTenantCommand(string ActorSubject, string OriginJson);
public sealed record SaveOpeningBalancesCommand(Command Command, string ActorSubject, string OriginJson);
public sealed record CreatePlanCommand(M01PlanWrite Request);
public sealed record UpdatePlanCommand(string Code, M01PlanWrite Request);
public sealed record AssignSubscriptionCommand(
    Guid TenantId, M01SubscriptionAssignment Request, Guid ActorIdentityId, string ActorEmail, string OriginJson);
public sealed record ChangeSubscriptionStatusCommand(
    Guid TenantId, string Action, M01SubscriptionAction Request, Guid ActorIdentityId, string ActorEmail, string OriginJson);

public sealed class ProvisionTenantHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(ProvisionTenantCommand command, CancellationToken ct) =>
        writeStore.ProvisionTenantAsync(
            command.Request, command.ActorSubject, command.ActorIdentityId, command.ActorEmail, command.OriginJson, ct);
}

public sealed class ChangeLegacyTenantStatusHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(ChangeLegacyTenantStatusCommand command, CancellationToken ct) =>
        writeStore.ChangeLegacyTenantStatusAsync(
            command.TenantId, command.Command, command.ActorSubject, command.ActorIdentityId, command.ActorEmail, command.OriginJson, ct);
}

public sealed class SaveSetupStepHandler(IOnboardingWriteStore writeStore)
{
    public Task SaveAsync(SaveSetupStepCommand command, CancellationToken ct) =>
        writeStore.SaveSetupStepAsync(command.Step, command.Command, command.ActorSubject, command.OriginJson, ct);
}

public sealed class GoLiveHandler(IOnboardingWriteStore writeStore)
{
    public Task GoLiveAsync(GoLiveCommand command, CancellationToken ct) =>
        writeStore.GoLiveAsync(command.Version, command.ActorSubject, command.OriginJson, ct);
}

public sealed class ExportTenantHandler(IOnboardingWriteStore writeStore)
{
    public Task<TenantExportOutput> HandleAsync(ExportTenantCommand command, CancellationToken ct) =>
        writeStore.ExportTenantAsync(command.ActorSubject, command.OriginJson, ct);
}

public sealed class SaveOpeningBalancesHandler(IOnboardingWriteStore writeStore)
{
    public Task SaveAsync(SaveOpeningBalancesCommand command, CancellationToken ct) =>
        writeStore.SaveOpeningBalancesAsync(command.Command, command.ActorSubject, command.OriginJson, ct);
}

public sealed class CreatePlanHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(CreatePlanCommand command, CancellationToken ct) =>
        writeStore.CreatePlanAsync(command.Request, ct);
}

public sealed class UpdatePlanHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(UpdatePlanCommand command, CancellationToken ct) =>
        writeStore.UpdatePlanAsync(command.Code, command.Request, ct);
}

public sealed class AssignSubscriptionHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(AssignSubscriptionCommand command, CancellationToken ct) =>
        writeStore.AssignSubscriptionAsync(
            command.TenantId, command.Request, command.ActorIdentityId, command.ActorEmail, command.OriginJson, ct);
}

public sealed class ChangeSubscriptionStatusHandler(IOnboardingWriteStore writeStore)
{
    public Task<ApplicationResult> HandleAsync(ChangeSubscriptionStatusCommand command, CancellationToken ct) =>
        writeStore.ChangeSubscriptionStatusAsync(
            command.TenantId, command.Action, command.Request, command.ActorIdentityId, command.ActorEmail, command.OriginJson, ct);
}
