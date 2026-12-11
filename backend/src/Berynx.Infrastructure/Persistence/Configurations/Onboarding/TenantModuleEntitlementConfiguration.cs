using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class TenantModuleEntitlementConfiguration : IEntityTypeConfiguration<TenantModuleEntitlement>
{
    public void Configure(EntityTypeBuilder<TenantModuleEntitlement> e)
    {
        e.ToTable("platform_tenant_entitlement", table =>
            table.HasCheckConstraint("CK_platform_tenant_entitlement_source",
                "\"Source\" IN ('Plan', 'AddOn')"));
        e.HasKey(x => new { x.TenantId, x.ModuleCode });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<PlatformModule>().WithMany().HasForeignKey(x => x.ModuleCode)
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Source).HasMaxLength(24);
        e.HasIndex(x => new { x.TenantId, x.IsEnabled, x.EffectiveUntil });
    }
}
