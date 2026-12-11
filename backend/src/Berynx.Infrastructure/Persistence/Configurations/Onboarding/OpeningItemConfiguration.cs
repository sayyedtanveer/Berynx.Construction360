using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class OpeningItemConfiguration : IEntityTypeConfiguration<OpeningItem>
{
    public void Configure(EntityTypeBuilder<OpeningItem> e)
    {
        e.ToTable("onboarding_opening");
        e.HasKey(x => new { x.TenantId, x.Id });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Debit).HasPrecision(18, 2);
        e.Property(x => x.Credit).HasPrecision(18, 2);
    }
}
