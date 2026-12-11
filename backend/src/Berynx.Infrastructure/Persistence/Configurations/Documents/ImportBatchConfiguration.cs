using Berynx.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Documents;

public sealed class ImportBatchConfiguration : IEntityTypeConfiguration<M18ImportBatch>
{
    public void Configure(EntityTypeBuilder<M18ImportBatch> e)
    {
        e.ToTable("m18_import_batch");
        e.HasKey(x => new { x.TenantId, x.BatchId });
        e.Property(x => x.ImportType).HasMaxLength(40);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.ErrorSummaryJson).HasMaxLength(4000);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.ImportType, x.CreatedAt });
    }
}
