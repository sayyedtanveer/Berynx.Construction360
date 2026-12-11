using Berynx.Api.Onboarding;
using Berynx.Application.IdentityAccess;
using Berynx.Application.IdentityAccess.Commands;
using Berynx.Application.IdentityAccess.Queries;
using Berynx.Application.Tenancy;
using Berynx.Infrastructure.IdentityAccess;

namespace Berynx.Api.IdentityAccess;

public static class IdentityAccessModuleEndpoints
{
    public static IServiceCollection AddIdentityAccessModule(this IServiceCollection services)
    {
        services.AddScoped<ITenantEntitlementService>(sp => sp.GetRequiredService<TenantEntitlementService>());

        services.AddScoped<IIdentityAccessReadStore, EfIdentityAccessReadStore>();
        services.AddScoped<IIdentityAccessWriteStore, EfIdentityAccessWriteStore>();

        services.AddScoped<GetSecurityPolicyHandler>();
        services.AddScoped<GetUsersHandler>();
        services.AddScoped<GetScopesHandler>();
        services.AddScoped<GetUserContextHandler>();
        services.AddScoped<GetUserOpenTasksHandler>();
        services.AddScoped<GetRolesHandler>();
        services.AddScoped<GetApprovalRulesHandler>();
        services.AddScoped<GetApprovalInboxHandler>();
        services.AddScoped<GetNotificationsHandler>();
        services.AddScoped<GetDelegationsHandler>();
        services.AddScoped<GetAuditEventsHandler>();
        services.AddScoped<ExportAuditEventsHandler>();
        services.AddScoped<GetProfileHandler>();
        services.AddScoped<GetActiveSessionsHandler>();

        services.AddScoped<UpdateSecurityPolicyHandler>();
        services.AddScoped<InviteUserHandler>();
        services.AddScoped<ResendInvitationHandler>();
        services.AddScoped<UpdateUserRolesHandler>();
        services.AddScoped<RevokeInvitationHandler>();
        services.AddScoped<DeactivateUserHandler>();
        services.AddScoped<ActivateUserHandler>();
        services.AddScoped<CreateRoleHandler>();
        services.AddScoped<CloneRoleHandler>();
        services.AddScoped<UpdateRoleHandler>();
        services.AddScoped<DeleteRoleHandler>();
        services.AddScoped<CreateApprovalRuleHandler>();
        services.AddScoped<UpdateApprovalRuleHandler>();
        services.AddScoped<DeleteApprovalRuleHandler>();
        services.AddScoped<MarkNotificationReadHandler>();
        services.AddScoped<DecideApprovalHandler>();
        services.AddScoped<CreateDelegationHandler>();
        services.AddScoped<RevokeDelegationHandler>();
        services.AddScoped<UpdateProfileHandler>();
        services.AddScoped<RecordMfaAuditHandler>();

        return services;
    }

    public static void MapM02(this WebApplication app)
    {
        var auth = app.MapGroup("/api/v1/m02/auth");
        auth.RequireRateLimiting("m02-auth");
        auth.MapAuthEndpoints();

        var api = app.MapGroup("/api/v1/m02")
            .RequireAuthorization(p => p.RequireClaim("sub").RequireClaim("tenant_id"));
        api.AddEndpointFilter(async (context, next) =>
        {
            var authorization = context.HttpContext.RequestServices.GetRequiredService<TenantAuthorizationService>();
            var path = context.HttpContext.Request.Path.Value;
            await authorization.RequireModule(
                "M02",
                !HttpMethods.IsGet(context.HttpContext.Request.Method),
                path == "/api/v1/onboarding/export",
                context.HttpContext.RequestAborted);
            return await next(context);
        });

        api.MapUserAccessEndpoints();
        api.MapRolePermissionEndpoints();
        api.MapApprovalWorkflowEndpoints();
        api.MapDelegationAuditEndpoints();
        api.MapProfileSessionEndpoints();
    }
}
