using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Onboarding;
using Berynx.Application.Tenancy;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Berynx.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Berynx.Infrastructure.Onboarding;

public sealed class EfOnboardingWriteStore(
    BerynxDbContext db,
    OnboardingStore store,
    DbContextOptions<BerynxDbContext> options,
    IConfiguration cfg,
    UserManager<M02IdentityUser> identityUsers) : IOnboardingWriteStore
{
    private sealed record PlatformScope(Guid TenantId) : ICurrentTenantContext;
    private sealed record PlanTerms(
        string PlanCode, long PlanVersion, long MaxUsers, long MaxStorageBytes,
        long MaxDocumentsPerMonth, long MaxMessagesPerMonth, long MaxApiRequestsPerMonth,
        int TrialDays, int GracePeriodDays, decimal? PriceAmount, string Currency,
        string[] IncludedModules, string[] AddOnModules);

    public async Task<ApplicationResult> ProvisionTenantAsync(
        M01TenantProvisionRequest r, string actorSubject, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct)
    {
        var scope = new PlatformScope(r.RequestId);
        await using var tenantDb = new BerynxDbContext(options, scope);
        var plan = await tenantDb.Set<PlatformPlan>().SingleOrDefaultAsync(x => x.PlanCode == r.Plan && x.IsActive, ct);
        if (plan is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["plan"] = ["Choose an active catalogue plan."] });
        var included = await tenantDb.Set<PlatformPlanModule>().AsNoTracking()
            .Where(x => x.PlanCode == plan.PlanCode).Select(x => x.ModuleCode).ToArrayAsync(ct);
        var modulesCatalog = await tenantDb.Set<PlatformModule>().AsNoTracking()
            .Where(x => x.IsActive).ToListAsync(ct);
        var addons = r.AddOnModules ?? [];
        var addonCodes = addons.ToHashSet(StringComparer.Ordinal);
        var includedActiveCount = included.Count(code =>
            modulesCatalog.Any(module => module.ModuleCode == code));
        if (addonCodes.Count != addons.Length ||
            modulesCatalog.Where(x => addonCodes.Contains(x.ModuleCode) && !x.IsCore).Count() != addonCodes.Count ||
            includedActiveCount != included.Length ||
            included.Any(addonCodes.Contains) ||
            !modulesCatalog.Where(x => x.IsCore).All(x => included.Contains(x.ModuleCode, StringComparer.Ordinal)))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["addOnModules"] = ["Choose active non-core add-ons; the plan must include all core modules."]
            });
        var modules = included.Concat(addons).Distinct(StringComparer.Ordinal).ToArray();
        var limits = new Limits(plan.MaxUsers, plan.MaxStorageBytes,
            plan.MaxDocumentsPerMonth, plan.MaxMessagesPerMonth, plan.MaxApiRequestsPerMonth);
        var provision = new Provision(r.RequestId, r.Name, plan.PlanCode, r.AdminEmail, modules, limits);
        var scopedStore = new OnboardingStore(tenantDb, scope) { Origin = originJson };
        var existing = await tenantDb.Set<SetupEvent>().SingleOrDefaultAsync(x => x.Action == "Provision", ct);
        if (existing != null)
        {
            if (existing.Actor != actorSubject ||
                !JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(existing.After),
                    JsonSerializer.SerializeToElement(provision, Workflow.Json)))
                return ApplicationResult.Conflict();
        }
        else
        {
            var defaults = new Setup
            {
                Taxes = cfg.GetSection("Onboarding:TaxDefaults").Get<List<TaxDefault>>() ?? []
            };
            defaults.Ledgers = cfg.GetSection("Onboarding:ChartOfAccounts").Get<LedgerDefinition[]>() ?? defaults.Ledgers;
            defaults.NumberingDefaults = SetupRules.Documents.ToDictionary(d => d,
                d => cfg[$"Onboarding:Numbering:{d}"] ?? Workflow.DefaultNumberingPattern);
            await scopedStore.Create(provision, actorSubject, defaults);
        }
        var tenant = await tenantDb.Set<Tenant>().SingleAsync(ct);
        if (tenant.CurrentSubscriptionId is null)
        {
            CreateInitialSubscription(
                tenantDb, tenant, plan, included, addons, actorIdentityId, actorEmail, originJson, DateTimeOffset.UtcNow);
            tenant.Version++;
            await tenantDb.SaveChangesAsync(ct);
        }
        await EnsureFirstAdminIdentity(provision, tenantDb, ct);
        return ApplicationResult.Created($"/api/v1/platform/tenants/{r.RequestId}", new { tenantId = r.RequestId });
    }

    public async Task<ApplicationResult> ChangeLegacyTenantStatusAsync(
        Guid id, Command c, string actorSubject, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct)
    {
        var scope = new PlatformScope(id);
        await using var tenantDb = new BerynxDbContext(options, scope);
        var currentTenant = await tenantDb.Set<Tenant>().SingleOrDefaultAsync(ct);
        if (currentTenant is null)
            return ApplicationResult.NotFound();
        if (currentTenant.CurrentSubscriptionId is not null)
            return ApplicationResult.Conflict(new { detail = "Use the subscription activation and lifecycle controls for catalog-backed tenants." });
        var change = c.Data.Read<M01StatusChange>();
        Workflow.Require(!string.IsNullOrWhiteSpace(change.Reason), "Provide a lifecycle change reason.");
        AddAudit(
            tenantDb, id, actorIdentityId, actorEmail, originJson, id, "Legacy tenant lifecycle changed", "Tenant", change.Reason,
            JsonSerializer.Serialize(new { currentTenant.Status }, Workflow.Json),
            JsonSerializer.Serialize(new { change.Status }, Workflow.Json));
        var scopedStore = new OnboardingStore(tenantDb, scope) { Origin = originJson };
        await scopedStore.Mutate(c.Version, "Lifecycle: " + change.Reason, actorSubject, (t, _) => SetupRules.Transition(t, change.Status, DateTimeOffset.UtcNow), true);
        return ApplicationResult.Ok();
    }

    public async Task SaveSetupStepAsync(
        int step, Command c, string actorSubject, string originJson, CancellationToken ct)
    {
        store.Origin = originJson;
        await store.Mutate(c.Version, $"Setup step {step}", actorSubject, (_, s) => Workflow.Save(s, step, c.Data));
    }

    public async Task GoLiveAsync(
        long version, string actorSubject, string originJson, CancellationToken ct)
    {
        store.Origin = originJson;
        await store.GoLive(version, actorSubject);
    }

    public async Task<TenantExportOutput> ExportTenantAsync(
        string actorSubject, string originJson, CancellationToken ct)
    {
        store.Origin = originJson;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, ct);
        var t = await store.Current();
        await db.Entry(t).ReloadAsync(ct);
        if (t.CancelledAt?.AddDays(30) <= DateTimeOffset.UtcNow)
            return new TenantExportOutput(true, null);
        var numbers = await db.Database.SqlQuery<string>($"""
            SELECT row_to_json(n)::text AS "Value" FROM onboarding_number n WHERE tenant_id={t.TenantId}
            """).ToListAsync(ct);
        var deliveries = await db.Database.SqlQuery<string>($"""
            SELECT row_to_json(i)::text AS "Value" FROM onboarding_invitation i WHERE tenant_id={t.TenantId}
            """).ToListAsync(ct);
        var data = new
        {
            tenant = t,
            deliveries,
            openings = await db.Set<OpeningItem>().ToListAsync(ct),
            audit = await db.Set<SetupEvent>().ToListAsync(ct),
            numbers
        };
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        using (var output = zip.CreateEntry("tenant.json").Open())
            JsonSerializer.Serialize(output, data, Workflow.Json);
        store.Audit(t, "Export", actorSubject, "{}", "{}");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new TenantExportOutput(false, stream.ToArray());
    }

    public async Task SaveOpeningBalancesAsync(
        Command c, string actorSubject, string originJson, CancellationToken ct)
    {
        store.Origin = originJson;
        await store.SaveOpenings(c.Version, c.Data.Read<OpeningItem[]>(), actorSubject);
    }

    public async Task<ApplicationResult> CreatePlanAsync(M01PlanWrite request, CancellationToken ct)
    {
        var plan = ToPlan(request);
        plan.Validate();
        if (await db.Set<PlatformPlan>().AnyAsync(x => x.PlanCode == plan.PlanCode, ct))
            return ApplicationResult.Conflict(new { detail = "A plan with this code already exists." });
        var modules = await ValidatePlanModules(db, request.IncludedModules, ct);
        if (modules is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["includedModules"] = ["Select active catalogue modules and include every core module."]
            });
        db.Add(plan);
        db.AddRange(modules.Select(code => new PlatformPlanModule
        {
            PlanCode = plan.PlanCode,
            ModuleCode = code
        }));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/platform/plans/{plan.PlanCode}", new { plan.PlanCode, plan.Version });
    }

    public async Task<ApplicationResult> UpdatePlanAsync(string code, M01PlanWrite request, CancellationToken ct)
    {
        var plan = await db.Set<PlatformPlan>().SingleOrDefaultAsync(x => x.PlanCode == code, ct);
        if (plan is null)
            return ApplicationResult.NotFound();
        if (request.Version != plan.Version)
            return ApplicationResult.Conflict(new { detail = "The plan changed. Reload it before saving." });
        var proposed = ToPlan(request);
        proposed.PlanCode = code;
        proposed.Validate();
        var modules = await ValidatePlanModules(db, request.IncludedModules, ct);
        if (modules is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["includedModules"] = ["Select active catalogue modules and include every core module."]
            });

        plan.Name = proposed.Name;
        plan.Description = proposed.Description;
        plan.IsActive = proposed.IsActive;
        plan.MaxUsers = proposed.MaxUsers;
        plan.MaxStorageBytes = proposed.MaxStorageBytes;
        plan.MaxDocumentsPerMonth = proposed.MaxDocumentsPerMonth;
        plan.MaxMessagesPerMonth = proposed.MaxMessagesPerMonth;
        plan.MaxApiRequestsPerMonth = proposed.MaxApiRequestsPerMonth;
        plan.TrialDays = proposed.TrialDays;
        plan.GracePeriodDays = proposed.GracePeriodDays;
        plan.PriceAmount = proposed.PriceAmount;
        plan.Currency = proposed.Currency;
        plan.Version++;
        var existingModules = await db.Set<PlatformPlanModule>()
            .Where(x => x.PlanCode == code).ToListAsync(ct);
        db.RemoveRange(existingModules);
        db.AddRange(modules.Select(module => new PlatformPlanModule
        {
            PlanCode = code,
            ModuleCode = module
        }));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { plan.PlanCode, plan.Version });
    }

    public async Task<ApplicationResult> AssignSubscriptionAsync(
        Guid tenantId, M01SubscriptionAssignment request, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["A reason is required."] });
        if (request.Status is not (SubscriptionLifecycle.Trial or SubscriptionLifecycle.Active))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["status"] = ["Choose Trial or Active for a plan assignment."] });
        if (request.StartsAt >= request.EndsAt)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["endsAt"] = ["End time must follow the effective start."] });
        if (request.EndsAt <= DateTimeOffset.UtcNow)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["endsAt"] = ["Choose a future end date; use renewal controls to extend an existing term."] });

        await using var tenantDb = new BerynxDbContext(options, new PlatformScope(tenantId));
        await using var transaction = await tenantDb.Database.BeginTransactionAsync(ct);
        var tenant = await tenantDb.Set<Tenant>().SingleOrDefaultAsync(ct);
        if (tenant is null)
            return ApplicationResult.NotFound();
        var current = tenant.CurrentSubscriptionId is { } currentId
            ? await tenantDb.Set<TenantSubscription>().SingleOrDefaultAsync(x => x.SubscriptionId == currentId, ct)
            : null;
        var now = DateTimeOffset.UtcNow;
        if (current is not null && request.StartsAt > now)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["startsAt"] = ["A future plan change cannot replace an effective subscription. Choose the current effective date."]
            });
        if ((current?.Version ?? 0) != request.Version)
            return ApplicationResult.Conflict(new { detail = "The subscription changed. Reload tenant details before applying this change." });
        if (tenant.Status == SubscriptionLifecycle.Cancelled ||
            current?.Status == SubscriptionLifecycle.Cancelled)
            return ApplicationResult.Conflict(new { detail = "Cancelled tenants are terminal; provision a new tenant instead." });
        if (current is not null &&
            SubscriptionLifecycle.EffectiveStatus(current, now) == SubscriptionLifecycle.Suspended)
            return ApplicationResult.Conflict(new { detail = "Reactivate the suspended subscription before changing its plan." });

        var plan = await tenantDb.Set<PlatformPlan>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.PlanCode == request.PlanCode && x.IsActive, ct);
        if (plan is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["planCode"] = ["Choose an active plan."] });
        var included = await tenantDb.Set<PlatformPlanModule>().AsNoTracking()
            .Where(x => x.PlanCode == plan.PlanCode)
            .Select(x => x.ModuleCode).ToArrayAsync(ct);
        var addons = await ValidateAddOns(tenantDb, request.AddOnModules, ct);
        if (addons is null)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["addOnModules"] = ["Choose active non-core modules not already included in the plan."] });
        if (included.Length == 0 || !await IncludesAllCoreModules(tenantDb, included, ct))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["planCode"] = ["The plan must include all required core modules."] });

        if (current is not null && MatchesSavedAssignment(current, plan, request, included, addons))
            return ApplicationResult.Ok(new
            {
                current.SubscriptionId, current.PlanCode, current.Status, current.Version, unchanged = true
            });

        var setup = OnboardingStore.Decode(tenant);
        var usage = await EfOnboardingReadStore.ComputeUsageAsync(tenantDb, tenant, setup, ct);
        if (usage.users > plan.MaxUsers || usage.storageBytes > plan.MaxStorageBytes ||
            usage.documents > plan.MaxDocumentsPerMonth || usage.messages > plan.MaxMessagesPerMonth ||
            usage.apiRequests > plan.MaxApiRequestsPerMonth)
            return ApplicationResult.Conflict(new { detail = "The proposed plan is below current usage. Reduce usage or choose a plan with sufficient limits." });

        var modules = included.Concat(addons).Distinct(StringComparer.Ordinal).OrderBy(x => x).ToArray();
        var terms = new PlanTerms(
            plan.PlanCode, plan.Version, plan.MaxUsers, plan.MaxStorageBytes,
            plan.MaxDocumentsPerMonth, plan.MaxMessagesPerMonth, plan.MaxApiRequestsPerMonth,
            plan.TrialDays, plan.GracePeriodDays, plan.PriceAmount, plan.Currency,
            included, addons);
        var before = current is null ? "{}" : current.TermsSnapshot;
        var isNewSubscription = current is null;
        if (current is null)
        {
            current = new TenantSubscription
            {
                TenantId = tenantId,
                SubscriptionId = Guid.NewGuid(),
                PlanCode = plan.PlanCode,
                PlanVersion = plan.Version,
                Version = 1
            };
            tenantDb.Add(current);
            tenant.CurrentSubscriptionId = current.SubscriptionId;
        }
        current.PlanCode = plan.PlanCode;
        current.PlanVersion = plan.Version;
        if (isNewSubscription)
            current.Status = request.Status;
        current.StartsAt = request.StartsAt;
        current.EndsAt = request.EndsAt;
        current.GraceEndsAt = request.EndsAt.AddDays(plan.GracePeriodDays);
        current.IsCurrent = true;
        current.TermsSnapshot = JsonSerializer.Serialize(terms, Workflow.Json);
        if (!isNewSubscription)
            current.Version++;
        tenant.Plan = plan.PlanCode;
        tenant.Status = SubscriptionLifecycle.EffectiveStatus(current, now);
        tenant.Version++;
        setup.Modules = modules;
        setup.Limits = new Limits(plan.MaxUsers, plan.MaxStorageBytes,
            plan.MaxDocumentsPerMonth, plan.MaxMessagesPerMonth, plan.MaxApiRequestsPerMonth);
        tenant.Configuration = OnboardingStore.Encode(setup);
        await ReplaceEntitlements(tenantDb, tenantId, modules, included, request.StartsAt, ct);
        AddAudit(tenantDb, tenantId, actorIdentityId, actorEmail, originJson, current.SubscriptionId, "Plan assigned",
            "Subscription", request.Reason, before, current.TermsSnapshot);
        try { await tenantDb.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The subscription changed. Reload tenant details before applying this change." });
        }
        await transaction.CommitAsync(ct);
        return ApplicationResult.Ok(new { current.SubscriptionId, current.PlanCode, current.Status, current.Version });
    }

    internal static bool MatchesSavedAssignment(TenantSubscription current, PlatformPlan plan,
        M01SubscriptionAssignment request, string[] included, string[] addons)
    {
        if (current.PlanCode != plan.PlanCode || current.PlanVersion != plan.Version ||
            current.StartsAt != request.StartsAt || current.EndsAt != request.EndsAt)
            return false;
        try
        {
            var terms = JsonSerializer.Deserialize<PlanTerms>(current.TermsSnapshot, Workflow.Json);
            return terms?.IncludedModules is { } savedIncluded && terms.AddOnModules is { } savedAddOns &&
                savedIncluded.ToHashSet(StringComparer.Ordinal).SetEquals(included) &&
                savedAddOns.ToHashSet(StringComparer.Ordinal).SetEquals(addons);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public async Task<ApplicationResult> ChangeSubscriptionStatusAsync(
        Guid tenantId, string action, M01SubscriptionAction request, Guid actorIdentityId,
        string actorEmail, string originJson, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["reason"] = ["A reason is required."] });
        await using var tenantDb = new BerynxDbContext(options, new PlatformScope(tenantId));
        await using var transaction = await tenantDb.Database.BeginTransactionAsync(ct);
        var tenant = await tenantDb.Set<Tenant>().SingleOrDefaultAsync(ct);
        if (tenant is null)
            return ApplicationResult.NotFound();
        var subscription = tenant.CurrentSubscriptionId is { } id
            ? await tenantDb.Set<TenantSubscription>().SingleOrDefaultAsync(x => x.SubscriptionId == id, ct)
            : null;
        if (subscription is null)
            return ApplicationResult.Conflict(new { detail = "Assign a plan before changing subscription status." });
        if (subscription.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The subscription changed. Reload tenant details before retrying." });

        var before = JsonSerializer.Serialize(subscription, Workflow.Json);
        var now = DateTimeOffset.UtcNow;
        var verb = action.ToLowerInvariant();
        if ((verb == "suspend" && subscription.Status == SubscriptionLifecycle.Suspended) ||
            (verb == "cancel" && subscription.Status == SubscriptionLifecycle.Cancelled) ||
            (verb is "activate" or "reactivate" && subscription.Status == SubscriptionLifecycle.Active &&
                request.EndsAt is { } end && end > now && subscription.EndsAt == end && subscription.StartsAt <= now))
            return ApplicationResult.Ok(new
            {
                subscription.SubscriptionId, subscription.Status, subscription.EndsAt,
                subscription.GraceEndsAt, subscription.Version, unchanged = true
            });
        switch (verb)
        {
            case "activate":
            case "reactivate":
                if (request.EndsAt is not { } activationEnd || activationEnd <= now)
                    return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["endsAt"] = ["Set an end date in the future."] });
                SubscriptionLifecycle.Transition(subscription, SubscriptionLifecycle.Active);
                subscription.StartsAt = now;
                subscription.EndsAt = activationEnd;
                subscription.GraceEndsAt = await GraceEnd(tenantDb, subscription.PlanCode, activationEnd, ct);
                break;
            case "renew":
                if (request.EndsAt is not { } renewalEnd ||
                    renewalEnd <= (subscription.EndsAt ?? now))
                    return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["endsAt"] = ["Renewal must extend the existing term."] });
                SubscriptionLifecycle.Transition(subscription, SubscriptionLifecycle.Active);
                subscription.EndsAt = renewalEnd;
                subscription.GraceEndsAt = await GraceEnd(tenantDb, subscription.PlanCode, renewalEnd, ct);
                break;
            case "suspend":
                SubscriptionLifecycle.Transition(subscription, SubscriptionLifecycle.Suspended);
                break;
            case "cancel":
                SubscriptionLifecycle.Transition(subscription, SubscriptionLifecycle.Cancelled);
                tenant.CancelledAt = now;
                break;
            default:
                return ApplicationResult.NotFound();
        }

        subscription.Version++;
        tenant.Status = subscription.Status;
        tenant.Version++;
        AddAudit(tenantDb, tenantId, actorIdentityId, actorEmail, originJson, subscription.SubscriptionId,
            "Subscription " + verb, "Subscription", request.Reason,
            before, JsonSerializer.Serialize(subscription, Workflow.Json));
        try { await tenantDb.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            return ApplicationResult.Conflict(new { detail = "The subscription changed. Reload tenant details before applying this change." });
        }
        await transaction.CommitAsync(ct);
        return ApplicationResult.Ok(new { subscription.SubscriptionId, subscription.Status, subscription.EndsAt, subscription.GraceEndsAt, subscription.Version });
    }

    private async Task EnsureFirstAdminIdentity(Provision request, BerynxDbContext tenantDb, CancellationToken ct)
    {
        var email = request.AdminEmail.Trim().ToLowerInvariant();
        var identity = await identityUsers.FindByEmailAsync(email);
        if (identity is null)
        {
            identity = new M02IdentityUser { UserName = email, Email = email, LockoutEnabled = true };
            var created = await identityUsers.CreateAsync(identity);
            if (!created.Succeeded)
                identity = await identityUsers.FindByEmailAsync(email);
            if (identity is null)
                throw new ValidationException("Could not create the first-admin identity account.");
        }

        var deliveryId = await tenantDb.Database.SqlQuery<Guid>($"""
            SELECT delivery_id AS "Value" FROM onboarding_invitation
            WHERE tenant_id={request.RequestId} AND email={email}
            """).SingleAsync(ct);
        var membership = await tenantDb.Set<M02User>().SingleOrDefaultAsync(x => x.Email == email, ct);
        if (membership is not null && membership.IdentityUserId != identity.Id)
            throw new InvalidOperationException("First-admin membership conflicts with an existing identity.");
        var role = await tenantDb.Set<M02Role>().SingleOrDefaultAsync(x => x.RoleKey == "TenantAdmin", ct)
            ?? throw new InvalidOperationException(
                "The M02 TenantAdmin role is unavailable; apply the reviewed M02 schema and seed first.");
        var now = DateTimeOffset.UtcNow;
        if (membership is null)
        {
            membership = new M02User
            {
                TenantId = request.RequestId, UserId = Guid.NewGuid(),
                IdentityUserId = identity.Id, ProviderSubject = identity.Id.ToString("D"),
                Email = email, DisplayName = email, Status = "Invited",
                InvitationDeliveryId = deliveryId, InviteExpiresAt = now.AddHours(72),
                InvitationDeliveredAt = null, InvitationAvailableAt = now
            };
            tenantDb.Add(membership);
        }
        else if (membership.Status == "Invited" && membership.InvitationDeliveryId is null)
        {
            membership.IdentityUserId = identity.Id;
            membership.ProviderSubject = identity.Id.ToString("D");
            membership.InvitationDeliveryId = deliveryId;
            membership.InviteExpiresAt = now.AddHours(72);
            membership.InvitationDeliveredAt = null;
            membership.Version++;
        }
        var hasAdmin = await tenantDb.Set<M02UserRole>().AnyAsync(x =>
            x.UserId == membership.UserId && x.RoleId == role.RoleId, ct);
        if (!hasAdmin)
            tenantDb.Add(new M02UserRole
            {
                TenantId = request.RequestId, AssignmentId = Guid.NewGuid(),
                UserId = membership.UserId, RoleId = role.RoleId,
                ScopeType = "All", AssignedAt = now, AssignedBy = "m01-first-admin"
            });
        if (tenantDb.Entry(membership).State == EntityState.Added)
            tenantDb.Add(new M02AuditEvent
            {
                TenantId = request.RequestId, EventId = Guid.NewGuid(),
                ActorSubject = "m01-provisioning", Action = "First-admin invitation queued",
                EntityType = "User", EntityId = membership.UserId,
                Before = "{}", After = JsonSerializer.Serialize(new { email, deliveryId }), At = now
            });
        await tenantDb.SaveChangesAsync(ct);
    }

    private static PlatformPlan ToPlan(M01PlanWrite request) => new()
    {
        PlanCode = request.PlanCode.Trim(), Name = request.Name.Trim(),
        Description = request.Description?.Trim() ?? "", IsActive = true,
        MaxUsers = request.MaxUsers, MaxStorageBytes = request.MaxStorageBytes,
        MaxDocumentsPerMonth = request.MaxDocumentsPerMonth,
        MaxMessagesPerMonth = request.MaxMessagesPerMonth,
        MaxApiRequestsPerMonth = request.MaxApiRequestsPerMonth,
        TrialDays = request.TrialDays, GracePeriodDays = request.GracePeriodDays,
        PriceAmount = request.PriceAmount, Currency = request.Currency,
        Version = request.Version == 0 ? 1 : request.Version
    };

    private static async Task<string[]?> ValidatePlanModules(BerynxDbContext db, string[]? selected, CancellationToken ct)
    {
        if (selected is null || selected.Distinct(StringComparer.Ordinal).Count() != selected.Length) return null;
        var modules = await db.Set<PlatformModule>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var codes = selected.ToHashSet(StringComparer.Ordinal);
        return modules.Where(x => codes.Contains(x.ModuleCode)).Count() == codes.Count &&
               modules.Where(x => x.IsCore).All(x => codes.Contains(x.ModuleCode)) ? selected : null;
    }

    private static async Task<string[]?> ValidateAddOns(BerynxDbContext db, string[]? selected, CancellationToken ct)
    {
        if (selected is null || selected.Distinct(StringComparer.Ordinal).Count() != selected.Length) return null;
        var modules = await db.Set<PlatformModule>().AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        var codes = selected.ToHashSet(StringComparer.Ordinal);
        return modules.Where(x => codes.Contains(x.ModuleCode) && !x.IsCore).Count() == codes.Count ? selected : null;
    }

    private static async Task<bool> IncludesAllCoreModules(BerynxDbContext db, string[] included, CancellationToken ct)
    {
        var core = await db.Set<PlatformModule>().AsNoTracking()
            .Where(x => x.IsCore && x.IsActive).Select(x => x.ModuleCode).ToListAsync(ct);
        return core.All(included.Contains);
    }

    private static async Task ReplaceEntitlements(
        BerynxDbContext db, Guid tenantId, string[] enabled, string[] included, DateTimeOffset startsAt, CancellationToken ct)
    {
        var old = await db.Set<TenantModuleEntitlement>().ToListAsync(ct);
        db.RemoveRange(old);
        var catalog = await db.Set<PlatformModule>().AsNoTracking().Select(module => module.ModuleCode).ToListAsync(ct);
        db.AddRange(catalog.Select(code => new TenantModuleEntitlement
        {
            TenantId = tenantId, ModuleCode = code,
            Source = included.Contains(code, StringComparer.Ordinal) ? "Plan" : "AddOn",
            IsEnabled = enabled.Contains(code, StringComparer.Ordinal), EffectiveFrom = startsAt
        }));
    }

    private static void CreateInitialSubscription(
        BerynxDbContext db, Tenant tenant, PlatformPlan plan, string[] included, string[] addons,
        Guid actorIdentityId, string actorEmail, string originJson, DateTimeOffset now)
    {
        var modules = included.Concat(addons).Distinct(StringComparer.Ordinal).OrderBy(x => x).ToArray();
        var endsAt = now.AddDays(plan.TrialDays);
        var subscription = new TenantSubscription
        {
            TenantId = tenant.TenantId, SubscriptionId = Guid.NewGuid(),
            PlanCode = plan.PlanCode, PlanVersion = plan.Version,
            Status = SubscriptionLifecycle.Trial, StartsAt = now, EndsAt = endsAt,
            GraceEndsAt = endsAt.AddDays(plan.GracePeriodDays), IsCurrent = true, Version = 1,
            TermsSnapshot = JsonSerializer.Serialize(new PlanTerms(
                plan.PlanCode, plan.Version, plan.MaxUsers, plan.MaxStorageBytes,
                plan.MaxDocumentsPerMonth, plan.MaxMessagesPerMonth, plan.MaxApiRequestsPerMonth,
                plan.TrialDays, plan.GracePeriodDays, plan.PriceAmount, plan.Currency,
                included, addons), Workflow.Json)
        };
        tenant.CurrentSubscriptionId = subscription.SubscriptionId;
        tenant.Plan = plan.PlanCode;
        tenant.Status = SubscriptionLifecycle.Trial;
        db.Add(subscription);
        var catalog = db.Set<PlatformModule>().AsNoTracking().Select(module => module.ModuleCode).ToArray();
        db.AddRange(catalog.Select(code => new TenantModuleEntitlement
        {
            TenantId = tenant.TenantId, ModuleCode = code,
            Source = included.Contains(code, StringComparer.Ordinal) ? "Plan" : "AddOn",
            IsEnabled = modules.Contains(code, StringComparer.Ordinal), EffectiveFrom = now
        }));
        AddAudit(db, tenant.TenantId, actorIdentityId, actorEmail, originJson, subscription.SubscriptionId,
            "Tenant provisioned", "Subscription", "Initial plan and add-ons assigned.", "{}", subscription.TermsSnapshot);
    }

    private static async Task<DateTimeOffset> GraceEnd(
        BerynxDbContext db, string planCode, DateTimeOffset endsAt, CancellationToken ct)
    {
        var days = await db.Set<PlatformPlan>().AsNoTracking()
            .Where(x => x.PlanCode == planCode).Select(x => x.GracePeriodDays).SingleAsync(ct);
        return endsAt.AddDays(days);
    }

    private static void AddAudit(
        BerynxDbContext db, Guid tenantId, Guid actorIdentityId, string actorEmail, string originJson,
        Guid entityId, string action, string entityType, string reason, string before, string after) =>
        db.Add(new SaaSLicenseAuditEvent
        {
            TenantId = tenantId, EventId = Guid.NewGuid(), ActorIdentityId = actorIdentityId,
            ActorEmail = actorEmail, Action = action, EntityType = entityType, EntityId = entityId,
            Reason = reason, Before = before, After = after, Origin = originJson, At = DateTimeOffset.UtcNow
        });
}
