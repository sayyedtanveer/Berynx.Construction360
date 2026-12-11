using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<M17Campaign>
{
    public void Configure(EntityTypeBuilder<M17Campaign> e)
    {
        e.ToTable("m17_campaign");
        e.HasKey(x => new { x.TenantId, x.CampaignId });
        e.Property(x => x.Name).HasMaxLength(120);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Channel).HasMaxLength(24);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Status });
    }
}
