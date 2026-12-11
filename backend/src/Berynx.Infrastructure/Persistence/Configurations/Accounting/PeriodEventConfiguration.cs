using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class PeriodEventConfiguration : IEntityTypeConfiguration<M12PeriodEvent>
{
    public void Configure(EntityTypeBuilder<M12PeriodEvent> e)
    {
        e.ToTable("m12_period_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.Reason).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.PeriodStart, x.OccurredAt });
    }
}
