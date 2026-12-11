using Berynx.Domain.DeliveryChallans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.DeliveryChallans;

public sealed class ChallanEventConfiguration : IEntityTypeConfiguration<M09ChallanEvent>
{
    public void Configure(EntityTypeBuilder<M09ChallanEvent> e)
    {
        e.ToTable("m09_challan_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.ChallanId, x.OccurredAt });
        e.HasOne<M09DeliveryChallan>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ChallanId }).OnDelete(DeleteBehavior.Restrict);
    }
}
