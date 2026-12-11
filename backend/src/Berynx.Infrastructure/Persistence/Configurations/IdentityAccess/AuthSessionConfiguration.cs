using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class AuthSessionConfiguration : IEntityTypeConfiguration<M02AuthSession>
{
    public void Configure(EntityTypeBuilder<M02AuthSession> e)
    {
        e.ToTable("m02_auth_session");
        e.HasKey(x => new { x.TenantId, x.SessionId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.UserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02IdentityUser>().WithMany().HasForeignKey(x => x.IdentityUserId)
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.UserId, x.RevokedAt });
    }
}
