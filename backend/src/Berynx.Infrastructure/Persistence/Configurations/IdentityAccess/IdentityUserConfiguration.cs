using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class IdentityUserConfiguration : IEntityTypeConfiguration<M02IdentityUser>
{
    public void Configure(EntityTypeBuilder<M02IdentityUser> e)
    {
        e.ToTable("m02_identity_user");
        e.Property(x => x.TotpSecretProtected).HasColumnName("TotpSecretProtected");
        e.Property(x => x.TotpPendingSecretProtected).HasColumnName("TotpPendingSecretProtected");
        e.HasIndex(x => x.NormalizedEmail).IsUnique().HasDatabaseName("EmailIndex");
    }
}
