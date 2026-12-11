using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class FollowUpConfiguration : IEntityTypeConfiguration<M04FollowUp>
{
    public void Configure(EntityTypeBuilder<M04FollowUp> e)
    {
        e.ToTable("m04_follow_up", table =>
            table.HasCheckConstraint("CK_m04_follow_up_status", "\"Status\" IN ('Pending','Completed','Cancelled')"));
        e.HasKey(x => new { x.TenantId, x.FollowUpId });
        e.Property(x => x.Action).HasMaxLength(24);
        e.Property(x => x.Status).HasMaxLength(16);
        e.Property(x => x.Outcome).HasMaxLength(1000);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Status, x.DueAt, x.OwnerUserId });
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.EnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
