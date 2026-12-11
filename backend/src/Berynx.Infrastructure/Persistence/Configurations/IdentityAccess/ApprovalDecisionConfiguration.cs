using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ApprovalDecisionConfiguration : IEntityTypeConfiguration<M02ApprovalDecision>
{
    public void Configure(EntityTypeBuilder<M02ApprovalDecision> e)
    {
        e.ToTable("m02_approval_decision");
        e.HasKey(x => new { x.TenantId, x.DecisionId });
        e.HasOne<M02ApprovalRequest>().WithMany().HasForeignKey(x => new { x.TenantId, x.RequestId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.ActorUserId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
