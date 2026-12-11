using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class AuthChallengeConfiguration : IEntityTypeConfiguration<M02AuthChallenge>
{
    public void Configure(EntityTypeBuilder<M02AuthChallenge> e)
    {
        e.ToTable("m02_auth_challenge");
        e.HasKey(x => x.ChallengeId);
        e.HasIndex(x => x.TokenHash).IsUnique();
        e.Property(x => x.Purpose).HasMaxLength(32);
        e.Property(x => x.TokenHash).HasMaxLength(64);
    }
}
