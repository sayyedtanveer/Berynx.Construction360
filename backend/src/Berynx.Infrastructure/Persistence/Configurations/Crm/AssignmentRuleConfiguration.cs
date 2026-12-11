using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class AssignmentRuleConfiguration : IEntityTypeConfiguration<M04AssignmentRule>
{
    public void Configure(EntityTypeBuilder<M04AssignmentRule> e)
    {
        e.ToTable("m04_assignment_rule");
        e.HasKey(x => new { x.TenantId, x.RuleId });
        e.Property(x => x.Source).HasMaxLength(24);
        e.Property(x => x.RegionStateCode).HasMaxLength(2);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Source, x.RegionStateCode, x.Priority });
    }
}
