using Berynx.Domain.Tenancy;

namespace Berynx.Domain.IdentityAccess;

public sealed class M02RolePermission : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RoleId { get; set; }
    public string PermissionCode { get; set; } = "";
}
