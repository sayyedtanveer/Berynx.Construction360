using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class TenantApiUsageConfiguration : IEntityTypeConfiguration<TenantApiUsage>
{
    public void Configure(EntityTypeBuilder<TenantApiUsage> e)
    {
        e.ToTable("platform_tenant_api_usage", table =>
            table.HasCheckConstraint("CK_platform_tenant_api_usage_count", "\"RequestCount\" >= 0"));
        e.HasKey(x => new { x.TenantId, x.MonthStart });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.MonthStart).HasColumnType("date");
    }
}
