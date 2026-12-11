using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class SystemRolePermissionConfiguration : IEntityTypeConfiguration<M02SystemRolePermission>
{
    public void Configure(EntityTypeBuilder<M02SystemRolePermission> e)
    {
        e.ToTable("m02_system_role_permission");
        e.HasKey(x => new { x.RoleKey, x.PermissionCode });
    }
}
