using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class SiteConfiguration : IEntityTypeConfiguration<M03Site>
{
    public void Configure(EntityTypeBuilder<M03Site> e)
    {
        e.ToTable("m03_site");
        e.HasKey(x => new { x.TenantId, x.SiteId });
        e.Property(x => x.Name).HasMaxLength(160);
        e.Property(x => x.City).HasMaxLength(100);
        e.Property(x => x.StateCode).HasMaxLength(2);
        e.Property(x => x.Gstin).HasMaxLength(15);
        e.Property(x => x.Latitude).HasPrecision(9, 6);
        e.Property(x => x.Longitude).HasPrecision(9, 6);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, PartyId = x.CustomerPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.Name }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId });
    }
}
