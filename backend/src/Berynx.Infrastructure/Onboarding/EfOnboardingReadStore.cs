using System.Text.Json;
using Berynx.Application.Onboarding;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Onboarding;

public sealed class EfOnboardingReadStore(
    BerynxDbContext db,
    OnboardingStore store,
    DbContextOptions<BerynxDbContext> options) : IOnboardingReadStore
{
    private sealed record PlatformScope(Guid TenantId) : ICurrentTenantContext;

    public async Task<string[]> GetUserPermissionsAsync(Guid userId, CancellationToken ct) =>
        await (
            from assignment in db.Set<M02UserRole>()
            join grant in db.Set<M02RolePermission>()
                on new { assignment.TenantId, assignment.RoleId }
                equals new { grant.TenantId, grant.RoleId }
            where assignment.UserId == userId
            select grant.PermissionCode
        ).Distinct().OrderBy(x => x).ToArrayAsync(ct);

    public async Task<object> ListTenantsAsync(int? page, CancellationToken ct)
    {
        var tenants = await db.Set<Tenant>().IgnoreQueryFilters()
            .OrderBy(t => t.Name).ThenBy(t => t.TenantId)
            .Skip(Math.Clamp((page ?? 1) - 1, 0, 100000) * 50).Take(50)
            .ToListAsync(ct);
        var subscriptionIds = tenants.Where(t => t.CurrentSubscriptionId.HasValue)
            .Select(t => t.CurrentSubscriptionId!.Value).ToArray();
        var subscriptions = await db.Set<TenantSubscription>().IgnoreQueryFilters()
            .Where(s => subscriptionIds.Contains(s.SubscriptionId))
            .ToDictionaryAsync(s => s.SubscriptionId, ct);
        return tenants.Select(t => new
        {
            t.TenantId,
            t.Name,
            t.Plan,
            status = t.CurrentSubscriptionId is { } id && subscriptions.TryGetValue(id, out var subscription)
                ? SubscriptionLifecycle.EffectiveStatus(subscription, DateTimeOffset.UtcNow)
                : t.Status,
            t.Version,
            exportUntil = t.CancelledAt?.AddDays(30)
        }).ToArray();
    }

    public Task<object> GetTenantViewAsync(CancellationToken ct) => store.View();

    public async Task<object> GetTenantUsageAsync(CancellationToken ct)
    {
        var t = await store.Current();
        var s = OnboardingStore.Decode(t);
        var subscription = t.CurrentSubscriptionId is { } subscriptionId
            ? await db.Set<TenantSubscription>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.SubscriptionId == subscriptionId, ct)
            : null;
        var volume = await db.Database.SqlQuery<long>($"""
            SELECT count(*) AS "Value" FROM onboarding_number WHERE tenant_id={t.TenantId}
            AND posted_at>=date_trunc('month',now() AT TIME ZONE 'Asia/Kolkata') AT TIME ZONE 'Asia/Kolkata'
            """).SingleAsync(ct);
        var messages = await db.Set<SetupEvent>().LongCountAsync(x => x.Action == "Invitation delivered", ct);
        var users = await db.Set<M02User>().LongCountAsync(
            x => x.Status == "Active" || x.Status == "Invited", ct);
        var currentMonth = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var apiRequests = await db.Set<TenantApiUsage>().AsNoTracking()
            .Where(x => x.MonthStart == currentMonth).Select(x => x.RequestCount).SingleOrDefaultAsync(ct);
        return new
        {
            t.Plan,
            status = subscription is null
                ? t.Status
                : SubscriptionLifecycle.EffectiveStatus(subscription, DateTimeOffset.UtcNow),
            metrics = new[]
            {
                Metric("Users", users, s.Limits.Users),
                Metric("Storage (bytes)", await store.Storage(s), s.Limits.Storage),
                Metric("Documents this month", volume, s.Limits.Documents),
                Metric("Messages sent", messages, s.Limits.Messages),
                Metric("API requests this month", apiRequests, s.Limits.ApiRequests)
            }
        };
    }

    public async Task<object> GetOpeningBalancesAsync(CancellationToken ct)
    {
        var t = await store.Current();
        return new
        {
            t.Version,
            t.Status,
            t.LiveAt,
            rows = await db.Set<OpeningItem>().ToListAsync(ct)
        };
    }

    public async Task<TenantAccessSnapshot> GetTenantAccessSnapshotAsync(CancellationToken ct)
    {
        var t = await store.Current();
        return new TenantAccessSnapshot(t.Version, t.Status);
    }

    public async Task<object> ListPlansAsync(CancellationToken ct)
    {
        var plans = await db.Set<PlatformPlan>().AsNoTracking()
            .OrderBy(x => x.Name).ToListAsync(ct);
        var modules = await db.Set<PlatformPlanModule>().AsNoTracking()
            .GroupBy(x => x.PlanCode)
            .ToDictionaryAsync(x => x.Key, x => x.Select(m => m.ModuleCode).OrderBy(m => m).ToArray(), ct);
        return plans.Select(plan => new
        {
            plan.PlanCode,
            plan.Name,
            plan.Description,
            plan.IsActive,
            plan.MaxUsers,
            plan.MaxStorageBytes,
            plan.MaxDocumentsPerMonth,
            plan.MaxMessagesPerMonth,
            plan.MaxApiRequestsPerMonth,
            plan.TrialDays,
            plan.GracePeriodDays,
            plan.PriceAmount,
            plan.Currency,
            plan.Version,
            includedModules = modules.GetValueOrDefault(plan.PlanCode, [])
        }).ToArray();
    }

    public async Task<object> ListModulesAsync(CancellationToken ct) =>
        await db.Set<PlatformModule>().AsNoTracking()
            .OrderByDescending(x => x.IsCore).ThenBy(x => x.SortOrder)
            .Select(x => new { x.ModuleCode, x.Name, x.Description, x.IsCore, x.IsActive, x.SortOrder })
            .ToListAsync(ct);

    public async Task<object?> GetPlatformTenantDetailAsync(Guid tenantId, CancellationToken ct)
    {
        await using var tenantDb = new BerynxDbContext(options, new PlatformScope(tenantId));
        var tenant = await tenantDb.Set<Tenant>().SingleOrDefaultAsync(ct);
        if (tenant is null) return null;

        var subscription = tenant.CurrentSubscriptionId is { } subscriptionId
            ? await tenantDb.Set<TenantSubscription>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.SubscriptionId == subscriptionId, ct)
            : null;
        var setup = OnboardingStore.Decode(tenant);
        var usage = await ComputeUsageAsync(tenantDb, tenant, setup, ct);
        var entitlements = await tenantDb.Set<TenantModuleEntitlement>().AsNoTracking()
            .OrderBy(x => x.ModuleCode)
            .Select(x => new { x.ModuleCode, x.Source, x.IsEnabled, x.EffectiveFrom, x.EffectiveUntil })
            .ToListAsync(ct);
        return new
        {
            tenant.TenantId,
            tenant.Name,
            tenant.Plan,
            status = subscription is null
                ? tenant.Status
                : SubscriptionLifecycle.EffectiveStatus(subscription, DateTimeOffset.UtcNow),
            tenant.Version,
            subscription,
            usage,
            entitlements,
            exportUntil = tenant.CancelledAt?.AddDays(30)
        };
    }

    public async Task<object?> GetPlatformTenantAuditAsync(Guid tenantId, CancellationToken ct)
    {
        await using var tenantDb = new BerynxDbContext(options, new PlatformScope(tenantId));
        if (!await tenantDb.Set<Tenant>().AnyAsync(ct))
            return null;
        return await tenantDb.Set<SaaSLicenseAuditEvent>().AsNoTracking()
            .OrderByDescending(x => x.At).Take(200)
            .Select(x => new
            {
                x.EventId, x.ActorEmail, x.Action, x.EntityType, x.EntityId,
                x.Reason, x.Before, x.After, x.At, x.Origin
            })
            .ToListAsync(ct);
    }

    internal static async Task<UsageSnapshot> ComputeUsageAsync(
        BerynxDbContext db, Tenant tenant, Setup setup, CancellationToken ct)
    {
        var users = await db.Set<M02User>().LongCountAsync(
            x => x.Status == "Active" || x.Status == "Invited", ct);
        var storage = await new OnboardingStore(db, new PlatformScope(tenant.TenantId))
            .Storage(setup);
        var documents = await db.Database.SqlQuery<long>($"""
            SELECT count(*) AS "Value" FROM onboarding_number
            WHERE tenant_id={tenant.TenantId}
              AND posted_at>=date_trunc('month',now() AT TIME ZONE 'Asia/Kolkata') AT TIME ZONE 'Asia/Kolkata'
            """).SingleAsync(ct);
        var messages = await db.Set<SetupEvent>().LongCountAsync(
            x => x.Action == "Invitation delivered", ct);
        var monthStart = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1);
        var apiRequests = await db.Set<TenantApiUsage>().AsNoTracking()
            .Where(x => x.TenantId == tenant.TenantId && x.MonthStart == monthStart)
            .Select(x => x.RequestCount).SingleOrDefaultAsync(ct);
        var limits = setup.Limits;
        return new UsageSnapshot(users, storage, documents, messages, apiRequests,
            new UsageQuotas(limits.Users, limits.Storage, limits.Documents, limits.Messages,
                limits.ApiRequests));
    }

    internal sealed record UsageQuotas(long users, long storageBytes, long documents, long messages, long apiRequests);
    internal sealed record UsageSnapshot(
        long users, long storageBytes, long documents, long messages, long apiRequests, UsageQuotas quotas);

    private static object Metric(string name, long used, long limit) => new
    {
        name,
        used,
        limit,
        warning = SetupRules.Warning(used, limit),
        blocked = used >= limit
    };
}
