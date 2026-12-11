using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class SaaSLicenseAuditEventConfiguration : IEntityTypeConfiguration<SaaSLicenseAuditEvent>
{
    public void Configure(EntityTypeBuilder<SaaSLicenseAuditEvent> e)
    {
        e.ToTable("platform_license_audit");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.ActorEmail).HasMaxLength(256);
        e.Property(x => x.Action).HasMaxLength(80);
        e.Property(x => x.EntityType).HasMaxLength(80);
        e.Property(x => x.Reason).HasMaxLength(1000);
        e.Property(x => x.Before).HasColumnType("jsonb");
        e.Property(x => x.After).HasColumnType("jsonb");
        e.Property(x => x.Origin).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.At });
    }
}
