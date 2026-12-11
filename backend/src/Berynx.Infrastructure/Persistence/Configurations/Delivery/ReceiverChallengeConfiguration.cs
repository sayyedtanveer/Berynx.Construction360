using Berynx.Domain.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Delivery;

public sealed class ReceiverChallengeConfiguration : IEntityTypeConfiguration<M08ReceiverChallenge>
{
    public void Configure(EntityTypeBuilder<M08ReceiverChallenge> e)
    {
        e.ToTable("m08_receiver_challenge");
        e.HasKey(x => new { x.TenantId, x.ChallengeId });
        e.Property(x => x.DestinationMobileProtected).HasMaxLength(500);
        e.Property(x => x.CodeHash).HasMaxLength(200);
        e.HasIndex(x => new { x.TenantId, x.TripId, x.CreatedAt });
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
    }
}
