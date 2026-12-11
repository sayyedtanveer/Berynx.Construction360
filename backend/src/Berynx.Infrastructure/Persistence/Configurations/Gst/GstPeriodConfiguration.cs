using Berynx.Domain.Gst;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Gst;

public sealed class GstPeriodConfiguration : IEntityTypeConfiguration<M13GstPeriod>
{
    public void Configure(EntityTypeBuilder<M13GstPeriod> e)
    {
        e.ToTable("m13_gst_period", table =>
            table.HasCheckConstraint("CK_m13_gst_period_dates", "\"PeriodEnd\" >= \"PeriodStart\""));
        e.HasKey(x => new { x.TenantId, x.PeriodStart });
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.ExternalAcknowledgement).HasMaxLength(160);
        e.Property(x => x.FilingSnapshotJson).HasColumnType("jsonb");
    }
}
