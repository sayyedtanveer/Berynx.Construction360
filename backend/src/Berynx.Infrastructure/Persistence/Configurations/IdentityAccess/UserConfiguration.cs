using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class UserConfiguration : IEntityTypeConfiguration<M02User>
{
    public void Configure(EntityTypeBuilder<M02User> e)
    {
        e.ToTable("m02_user");
        e.HasKey(x => new { x.TenantId, x.UserId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.ProviderSubject }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.Email }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.Mobile }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdentityUserId }).IsUnique();
        e.HasOne<M02IdentityUser>().WithMany().HasForeignKey(x => x.IdentityUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
