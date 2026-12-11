using Berynx.Domain.Onboarding;

namespace Berynx.Application.Onboarding;

public sealed record M01StatusChange(string Status, string Reason);
public sealed record M01Preview(Series Series, int StartMonth);
public sealed record M01VersionRequest(long Version);

public sealed record M01PlanWrite(
    string PlanCode,
    string Name,
    string Description,
    long MaxUsers,
    long MaxStorageBytes,
    long MaxDocumentsPerMonth,
    long MaxMessagesPerMonth,
    long MaxApiRequestsPerMonth,
    int TrialDays,
    int GracePeriodDays,
    decimal? PriceAmount,
    string Currency,
    string[] IncludedModules,
    long Version = 0);

public sealed record M01SubscriptionAssignment(
    string PlanCode,
    string[] AddOnModules,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Status,
    long Version,
    string Reason);

public sealed record M01SubscriptionAction(
    long Version,
    string Reason,
    DateTimeOffset? EndsAt = null);

public sealed record M01TenantProvisionRequest(
    Guid RequestId,
    string Name,
    string Plan,
    string AdminEmail,
    string[] AddOnModules);
