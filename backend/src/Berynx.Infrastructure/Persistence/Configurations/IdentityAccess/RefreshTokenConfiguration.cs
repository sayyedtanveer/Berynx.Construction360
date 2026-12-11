using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class RefreshTokenConfiguration : IEntityTypeConfiguration<M02RefreshToken>
{
    public void Configure(EntityTypeBuilder<M02RefreshToken> e)
    {
        e.ToTable("m02_refresh_token");
        e.HasKey(x => new { x.TenantId, x.TokenId });
        e.HasOne<M02AuthSession>().WithMany().HasForeignKey(x => new { x.TenantId, x.SessionId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.TokenHash }).IsUnique();
        e.Property(x => x.TokenHash).HasMaxLength(64);
    }
}
