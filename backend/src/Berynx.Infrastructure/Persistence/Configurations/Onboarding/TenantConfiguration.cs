using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> e)
    {
        e.ToTable("onboarding_tenant");
        e.HasKey(t => t.TenantId);
        e.Property(t => t.Version).IsConcurrencyToken();
        e.Property(t => t.Configuration).HasColumnType("jsonb");
        e.HasIndex(t => t.CurrentSubscriptionId);
        e.HasOne<TenantSubscription>().WithMany()
            .HasForeignKey(t => new { t.TenantId, t.CurrentSubscriptionId })
            .HasPrincipalKey(s => new { s.TenantId, s.SubscriptionId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
