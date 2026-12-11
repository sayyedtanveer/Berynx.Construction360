using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class RoleConfiguration : IEntityTypeConfiguration<M02Role>
{
    public void Configure(EntityTypeBuilder<M02Role> e)
    {
        e.ToTable("m02_role");
        e.HasKey(x => new { x.TenantId, x.RoleId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02Role>().WithMany().HasForeignKey(x => new { x.TenantId, x.ClonedFromRoleId })
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.RoleKey }).IsUnique();
    }
}
