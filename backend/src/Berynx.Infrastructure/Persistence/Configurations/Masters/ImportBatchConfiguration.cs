using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class ImportBatchConfiguration : IEntityTypeConfiguration<M03ImportBatch>
{
    public void Configure(EntityTypeBuilder<M03ImportBatch> e)
    {
        e.ToTable("m03_import_batch");
        e.HasKey(x => new { x.TenantId, x.BatchId });
        e.Property(x => x.EntityType).HasMaxLength(32);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.SnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.Version).IsConcurrencyToken();
    }
}
