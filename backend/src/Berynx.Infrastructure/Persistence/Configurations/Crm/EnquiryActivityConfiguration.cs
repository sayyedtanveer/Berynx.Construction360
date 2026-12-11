using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class EnquiryActivityConfiguration : IEntityTypeConfiguration<M04EnquiryActivity>
{
    public void Configure(EntityTypeBuilder<M04EnquiryActivity> e)
    {
        e.ToTable("m04_enquiry_activity");
        e.HasKey(x => new { x.TenantId, x.ActivityId });
        e.Property(x => x.Kind).HasMaxLength(24);
        e.Property(x => x.Channel).HasMaxLength(24);
        e.Property(x => x.Outcome).HasMaxLength(500);
        e.Property(x => x.Notes).HasMaxLength(4000);
        e.HasIndex(x => new { x.TenantId, x.EnquiryId, x.At });
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.EnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
