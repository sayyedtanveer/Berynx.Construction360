using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class AssignmentAuditConfiguration : IEntityTypeConfiguration<M04AssignmentAudit>
{
    public void Configure(EntityTypeBuilder<M04AssignmentAudit> e)
    {
        e.ToTable("m04_assignment_audit");
        e.HasKey(x => new { x.TenantId, x.AssignmentAuditId });
        e.Property(x => x.Reason).HasMaxLength(500);
        e.HasIndex(x => new { x.TenantId, x.EnquiryId, x.At });
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.EnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
