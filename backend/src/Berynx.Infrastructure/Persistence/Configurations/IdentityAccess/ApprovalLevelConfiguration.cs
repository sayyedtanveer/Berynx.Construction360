using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ApprovalLevelConfiguration : IEntityTypeConfiguration<M02ApprovalLevel>
{
    public void Configure(EntityTypeBuilder<M02ApprovalLevel> e)
    {
        e.ToTable("m02_approval_level");
        e.HasKey(x => new { x.TenantId, x.RuleId, x.Level });
        e.HasOne<M02ApprovalRule>().WithMany().HasForeignKey(x => new { x.TenantId, x.RuleId })
            .OnDelete(DeleteBehavior.Cascade);
        e.HasOne<M02Role>().WithMany().HasForeignKey(x => new { x.TenantId, x.ApproverRoleId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.ApproverUserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02Role>().WithMany().HasForeignKey(x => new { x.TenantId, x.EscalationRoleId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.EscalationUserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
