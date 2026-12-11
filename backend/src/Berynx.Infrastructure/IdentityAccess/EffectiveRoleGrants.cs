using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Persistence;

namespace Berynx.Infrastructure.IdentityAccess;

public static class EffectiveRoleGrants
{
    public sealed record Grant(string Permission, string ScopeType, Guid? ScopeId);

    public static IQueryable<Grant> ForUser(BerynxDbContext db, Guid tenantId, Guid userId, string[] modules)
    {
        var assignments = from user in db.Set<M02User>()
                          join assignment in db.Set<M02UserRole>()
                              on new { user.TenantId, user.UserId } equals new { assignment.TenantId, assignment.UserId }
                          where user.TenantId == tenantId && user.UserId == userId && user.Status == "Active"
                          select assignment;
        var explicitGrants = from assignment in assignments
                             join permission in db.Set<M02RolePermission>() on new { assignment.TenantId, assignment.RoleId }
                                 equals new { permission.TenantId, permission.RoleId }
                             select new { Permission = permission.PermissionCode, assignment.ScopeType, assignment.ScopeId };
        var admin = from assignment in assignments
                    join role in db.Set<M02Role>() on new { assignment.TenantId, assignment.RoleId }
                        equals new { role.TenantId, role.RoleId }
                    where role.IsSystem && role.RoleKey == "TenantAdmin" && assignment.ScopeType == "All"
                    from permission in db.Set<M02PermissionCatalog>()
                    where modules.Contains(permission.Module.ToUpper()) &&
                          (permission.PermissionCode.EndsWith(".view") || permission.PermissionCode.EndsWith(".read")) &&
                          !permission.PermissionCode.StartsWith("global.")
                    select new { Permission = permission.PermissionCode, assignment.ScopeType, assignment.ScopeId };
        return explicitGrants.Union(admin).Select(x => new Grant(x.Permission, x.ScopeType, x.ScopeId));
    }
}
