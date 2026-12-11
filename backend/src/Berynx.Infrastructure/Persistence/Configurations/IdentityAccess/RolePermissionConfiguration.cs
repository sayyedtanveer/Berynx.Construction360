using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class RolePermissionConfiguration : IEntityTypeConfiguration<M02RolePermission>
{
    public void Configure(EntityTypeBuilder<M02RolePermission> e)
    {
        e.ToTable("m02_role_permission");
        e.HasKey(x => new { x.TenantId, x.RoleId, x.PermissionCode });
        e.HasOne<M02Role>().WithMany().HasForeignKey(x => new { x.TenantId, x.RoleId })
            .OnDelete(DeleteBehavior.Cascade);
        e.HasOne<M02PermissionCatalog>().WithMany().HasForeignKey(x => x.PermissionCode)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
