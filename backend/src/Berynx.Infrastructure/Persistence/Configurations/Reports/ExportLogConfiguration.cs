using Berynx.Domain.Reports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Reports;

public sealed class ExportLogConfiguration : IEntityTypeConfiguration<M16ExportLog>
{
    public void Configure(EntityTypeBuilder<M16ExportLog> e)
    {
        e.ToTable("m16_export_log");
        e.HasKey(x => new { x.TenantId, x.ExportId });
        e.Property(x => x.ReportCode).HasMaxLength(32);
        e.Property(x => x.FiltersJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.UserId, x.ExportedAt });
    }
}
