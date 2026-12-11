using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class CampaignRecipientConfiguration : IEntityTypeConfiguration<M17CampaignRecipient>
{
    public void Configure(EntityTypeBuilder<M17CampaignRecipient> e)
    {
        e.ToTable("m17_campaign_recipient");
        e.HasKey(x => new { x.TenantId, x.RecipientId });
        e.Property(x => x.ContactName).HasMaxLength(120);
        e.Property(x => x.ContactPhone).HasMaxLength(24);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.FailureReason).HasMaxLength(500);
        e.HasIndex(x => new { x.TenantId, x.CampaignId, x.Status });
    }
}
