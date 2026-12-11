using Berynx.Domain.DeliveryChallans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.DeliveryChallans;

public sealed class ChallanRevisionConfiguration : IEntityTypeConfiguration<M09ChallanRevision>
{
    public void Configure(EntityTypeBuilder<M09ChallanRevision> e)
    {
        e.ToTable("m09_challan_revision", table =>
            table.HasCheckConstraint("CK_m09_challan_revision_quantities",
                "\"RevisionNumber\" > 0 AND \"OriginalQuantity\" > 0 AND \"CorrectedQuantity\" > 0"));
        e.HasKey(x => new { x.TenantId, x.RevisionId });
        e.Property(x => x.Reason).HasMaxLength(1000);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.OriginalQuantity).HasPrecision(18, 3);
        e.Property(x => x.CorrectedQuantity).HasPrecision(18, 3);
        e.HasIndex(x => new { x.TenantId, x.ChallanId, x.RevisionNumber }).IsUnique();
        e.HasOne<M09DeliveryChallan>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ChallanId }).OnDelete(DeleteBehavior.Restrict);
    }
}
