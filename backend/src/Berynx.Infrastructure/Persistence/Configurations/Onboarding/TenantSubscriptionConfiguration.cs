using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class TenantSubscriptionConfiguration : IEntityTypeConfiguration<TenantSubscription>
{
    public void Configure(EntityTypeBuilder<TenantSubscription> e)
    {
        e.ToTable("platform_tenant_subscription", table =>
        {
            table.HasCheckConstraint("CK_platform_tenant_subscription_status",
                "\"Status\" IN ('Trial', 'Active', 'Grace', 'Suspended', 'Cancelled')");
            table.HasCheckConstraint("CK_platform_tenant_subscription_term",
                "\"EndsAt\" IS NULL OR \"StartsAt\" < \"EndsAt\"");
            table.HasCheckConstraint("CK_platform_tenant_subscription_grace",
                "\"GraceEndsAt\" IS NULL OR (\"EndsAt\" IS NOT NULL AND \"GraceEndsAt\" >= \"EndsAt\")");
        });
        e.HasKey(x => new { x.TenantId, x.SubscriptionId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<PlatformPlan>().WithMany().HasForeignKey(x => x.PlanCode)
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.PlanCode).HasMaxLength(48);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.TermsSnapshot).HasColumnType("jsonb");
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.IsCurrent })
            .IsUnique()
            .HasFilter("\"IsCurrent\" = TRUE");
        e.HasIndex(x => new { x.TenantId, x.Status, x.EndsAt });
    }
}
