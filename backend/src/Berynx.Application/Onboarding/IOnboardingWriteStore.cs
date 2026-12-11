using Berynx.Application.Common;
using Berynx.Domain.Onboarding;

namespace Berynx.Application.Onboarding;

public interface IOnboardingWriteStore
{
    Task<ApplicationResult> ProvisionTenantAsync(
        M01TenantProvisionRequest request, string actorSubject, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct);

    Task<ApplicationResult> ChangeLegacyTenantStatusAsync(
        Guid id, Command command, string actorSubject, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct);

    Task SaveSetupStepAsync(int step, Command command, string actorSubject, string originJson, CancellationToken ct);
    Task GoLiveAsync(long version, string actorSubject, string originJson, CancellationToken ct);
    Task<TenantExportOutput> ExportTenantAsync(string actorSubject, string originJson, CancellationToken ct);
    Task SaveOpeningBalancesAsync(Command command, string actorSubject, string originJson, CancellationToken ct);

    Task<ApplicationResult> CreatePlanAsync(M01PlanWrite request, CancellationToken ct);
    Task<ApplicationResult> UpdatePlanAsync(string code, M01PlanWrite request, CancellationToken ct);
    Task<ApplicationResult> AssignSubscriptionAsync(
        Guid tenantId, M01SubscriptionAssignment request, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct);
    Task<ApplicationResult> ChangeSubscriptionStatusAsync(
        Guid tenantId, string action, M01SubscriptionAction request, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct);
}

public sealed record TenantExportOutput(bool IsGone, byte[]? ZipBytes);
