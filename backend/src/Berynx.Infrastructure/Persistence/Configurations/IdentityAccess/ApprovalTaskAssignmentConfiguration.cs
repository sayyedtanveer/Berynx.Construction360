using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ApprovalTaskAssignmentConfiguration : IEntityTypeConfiguration<M02ApprovalTaskAssignment>
{
    public void Configure(EntityTypeBuilder<M02ApprovalTaskAssignment> e)
    {
        e.ToTable("m02_approval_task_assignment");
        e.HasKey(x => new { x.TenantId, x.RequestId, x.Level });
        e.HasOne<M02ApprovalRequest>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.RequestId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ApproverUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.AssignedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
