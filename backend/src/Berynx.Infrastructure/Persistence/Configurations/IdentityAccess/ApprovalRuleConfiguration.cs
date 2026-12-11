using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ApprovalRuleConfiguration : IEntityTypeConfiguration<M02ApprovalRule>
{
    public void Configure(EntityTypeBuilder<M02ApprovalRule> e)
    {
        e.ToTable("m02_approval_rule");
        e.HasKey(x => new { x.TenantId, x.RuleId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.AmountGreaterThan).HasPrecision(18, 2);
        e.Property(x => x.DiscountPercentGreaterThan).HasPrecision(9, 4);
        e.Property(x => x.MarginPercentBelow).HasPrecision(9, 4);
    }
}
