using System.Security.Claims;
using System.Text.Json;
using Berynx.Application.Onboarding;
using Berynx.Application.Onboarding.Commands;
using Berynx.Application.Onboarding.Queries;
using Berynx.Infrastructure.Onboarding;

namespace Berynx.Api.Onboarding;

internal static class OnboardingHttpOrigin
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string From(HttpContext http) => JsonSerializer.Serialize(new
    {
        roles = http.User.FindAll("role").Select(c => c.Value),
        ip = http.Connection.RemoteIpAddress?.ToString(),
        device = http.Request.Headers.UserAgent.ToString(),
        trace = http.TraceIdentifier
    }, Json);

    public static (string Subject, Guid IdentityId, string Email) Actor(ClaimsPrincipal p)
    {
        var sub = p.FindFirstValue("sub") ?? throw new UnauthorizedAccessException();
        var identityId = Guid.TryParse(sub, out var parsed) ? parsed : Guid.Empty;
        var email = p.FindFirstValue("email") ?? "";
        return (sub, identityId, email);
    }
}

public static class OnboardingModuleEndpoints
{
    public static IServiceCollection AddOnboardingModule(this IServiceCollection services)
    {
        services.AddScoped<PlatformFirstInvitationService>();
        services.AddScoped<IOnboardingReadStore, EfOnboardingReadStore>();
        services.AddScoped<IOnboardingWriteStore, EfOnboardingWriteStore>();

        services.AddScoped<ListTenantsHandler>();
        services.AddScoped<GetTenantViewHandler>();
        services.AddScoped<GetTenantUsageHandler>();
        services.AddScoped<GetOpeningBalancesHandler>();
        services.AddScoped<ListPlansHandler>();
        services.AddScoped<ListModulesHandler>();
        services.AddScoped<GetPlatformTenantDetailHandler>();
        services.AddScoped<GetPlatformTenantAuditHandler>();

        services.AddScoped<ProvisionTenantHandler>();
        services.AddScoped<ChangeLegacyTenantStatusHandler>();
        services.AddScoped<SaveSetupStepHandler>();
        services.AddScoped<GoLiveHandler>();
        services.AddScoped<ExportTenantHandler>();
        services.AddScoped<SaveOpeningBalancesHandler>();
        services.AddScoped<CreatePlanHandler>();
        services.AddScoped<UpdatePlanHandler>();
        services.AddScoped<AssignSubscriptionHandler>();
        services.AddScoped<ChangeSubscriptionStatusHandler>();

        return services;
    }

    public static void MapOnboarding(this WebApplication app)
    {
        app.MapAuthSessionEndpoints();

        var platformTenants = app.MapGroup("/api/v1/platform/tenants")
            .RequireAuthorization(p => p.RequireRole("PlatformAdmin").RequireClaim("sub"));
        platformTenants.MapPlatformTenantEndpoints();

        var tenant = app.MapGroup("/api/v1/onboarding")
            .RequireAuthorization(p => p.RequireClaim("sub").RequireClaim("tenant_id"));
        tenant.MapTenantSetupEndpoints();
        tenant.AddEndpointFilter(TenantAccess);

        var balances = app.MapGroup("/api/v1/openings")
            .RequireAuthorization(p => p.RequireClaim("sub").RequireClaim("tenant_id"));
        balances.MapOpeningBalanceEndpoints();
        balances.AddEndpointFilter(TenantAccess);
    }

    public static void MapPlatformSaaS(this WebApplication app)
    {
        var platform = app.MapGroup("/api/v1/platform")
            .RequireAuthorization(policy => policy.RequireRole("PlatformAdmin").RequireClaim("sub"));
        platform.MapPlatformPlanEndpoints();
        platform.MapPlatformSubscriptionEndpoints();
    }

    private static async ValueTask<object?> TenantAccess(EndpointFilterInvocationContext call, EndpointFilterDelegate next)
    {
        var http = call.HttpContext;
        if (http.User.HasClaim(c => c.Type == "branch_id"))
            return Results.Forbid();
        var authorization = http.RequestServices.GetRequiredService<TenantAuthorizationService>();
        var readStore = http.RequestServices.GetRequiredService<IOnboardingReadStore>();
        var isExport = http.Request.Path.Value == "/api/v1/onboarding/export";
        var t = await readStore.GetTenantAccessSnapshotAsync(http.RequestAborted);
        if (t.Status == "Cancelled" && !isExport)
            return Results.Forbid();
        var current = await authorization.CurrentUser(http.RequestAborted);
        if (!await authorization.CanAccess("M01", current.UserId,
                AccessPermission(http.Request.Path.Value, http.Request.Method),
                null, null, null, http.RequestAborted, isExport,
                !HttpMethods.IsGet(http.Request.Method)))
            return Results.Forbid();
        if (HttpMethods.IsGet(http.Request.Method))
            http.Response.Headers.ETag = $"\"{t.Version}\"";
        var expected = http.Request.Headers.IfMatch.ToString();
        if (expected.Length > 0 && expected != $"\"{t.Version}\"")
            return Results.StatusCode(412);
        return await next(call);
    }

    private static string AccessPermission(string? path, string method)
    {
        if (path == "/api/v1/onboarding/usage")
            return "usage.view";
        if (path == "/api/v1/onboarding/export")
            return "onboarding.export";
        if (path?.StartsWith("/api/v1/openings", StringComparison.Ordinal) == true)
        {
            if (path.EndsWith("/excel", StringComparison.Ordinal))
                return "opening.edit";
            return HttpMethods.IsGet(method) || path.EndsWith("/preview", StringComparison.Ordinal)
                ? "opening.view"
                : "opening.edit";
        }
        return HttpMethods.IsGet(method) || path?.EndsWith("/number-preview", StringComparison.Ordinal) == true
            ? "onboarding.view"
            : "onboarding.edit";
    }
}
