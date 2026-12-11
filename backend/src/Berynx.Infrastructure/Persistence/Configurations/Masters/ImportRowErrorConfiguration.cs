using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class ImportRowErrorConfiguration : IEntityTypeConfiguration<M03ImportRowError>
{
    public void Configure(EntityTypeBuilder<M03ImportRowError> e)
    {
        e.ToTable("m03_import_row_error");
        e.HasKey(x => new { x.TenantId, x.RowErrorId });
        e.Property(x => x.Message).HasMaxLength(1000);
        e.Property(x => x.RowJson).HasColumnType("jsonb");
        e.HasOne<M03ImportBatch>().WithMany().HasForeignKey(x => new { x.TenantId, x.BatchId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
