using Berynx.Domain.Onboarding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Onboarding;

public sealed class SetupEventConfiguration : IEntityTypeConfiguration<SetupEvent>
{
    public void Configure(EntityTypeBuilder<SetupEvent> e)
    {
        e.ToTable("onboarding_event");
        e.HasKey(x => new { x.TenantId, x.Id });
        e.HasOne<Tenant>().WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Origin).HasColumnType("jsonb");
        e.Property(x => x.Before).HasColumnType("jsonb");
        e.Property(x => x.After).HasColumnType("jsonb");
    }
}
