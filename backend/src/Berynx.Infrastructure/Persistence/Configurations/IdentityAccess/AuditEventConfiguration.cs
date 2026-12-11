using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<M02AuditEvent>
{
    public void Configure(EntityTypeBuilder<M02AuditEvent> e)
    {
        e.ToTable("m02_audit_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Before).HasColumnType("jsonb");
        e.Property(x => x.After).HasColumnType("jsonb");
    }
}
