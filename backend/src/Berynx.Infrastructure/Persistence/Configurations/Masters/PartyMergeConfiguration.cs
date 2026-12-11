using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PartyMergeConfiguration : IEntityTypeConfiguration<M03PartyMerge>
{
    public void Configure(EntityTypeBuilder<M03PartyMerge> e)
    {
        e.ToTable("m03_party_merge");
        e.HasKey(x => new { x.TenantId, x.MergeId });
        e.Property(x => x.Reason).HasMaxLength(500);
        e.Property(x => x.MergedBy).HasMaxLength(200);
        e.HasIndex(x => new { x.TenantId, x.SourcePartyId }).IsUnique();
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourcePartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SurvivorPartyId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
