using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class PromotionEventConfiguration : IEntityTypeConfiguration<M17PromotionEvent>
{
    public void Configure(EntityTypeBuilder<M17PromotionEvent> e)
    {
        e.ToTable("m17_promotion_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.OccurredAt });
    }
}
