using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<M02UserRole>
{
    public void Configure(EntityTypeBuilder<M02UserRole> e)
    {
        e.ToTable("m02_user_role");
        e.HasKey(x => new { x.TenantId, x.AssignmentId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.UserId })
            .OnDelete(DeleteBehavior.Cascade);
        e.HasOne<M02Role>().WithMany().HasForeignKey(x => new { x.TenantId, x.RoleId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.UserId, x.RoleId, x.ScopeType, x.ScopeId }).IsUnique();
    }
}
