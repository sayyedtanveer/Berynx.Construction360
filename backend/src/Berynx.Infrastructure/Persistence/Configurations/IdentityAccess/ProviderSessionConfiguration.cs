using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ProviderSessionConfiguration : IEntityTypeConfiguration<M02ProviderSession>
{
    public void Configure(EntityTypeBuilder<M02ProviderSession> e)
    {
        e.ToTable("m02_provider_session");
        e.HasKey(x => new { x.TenantId, x.ProviderSessionId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.UserId })
            .OnDelete(DeleteBehavior.Cascade);
    }
}
