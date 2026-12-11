using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class SlaAlertConfiguration : IEntityTypeConfiguration<M04SlaAlert>
{
    public void Configure(EntityTypeBuilder<M04SlaAlert> e)
    {
        e.ToTable("m04_sla_alert");
        e.HasKey(x => new { x.TenantId, x.EnquiryId });
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.EnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
