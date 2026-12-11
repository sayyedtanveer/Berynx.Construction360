using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderLinkedDocumentConfiguration : IEntityTypeConfiguration<M06LinkedDocument>
{
    public void Configure(EntityTypeBuilder<M06LinkedDocument> e)
    {
        e.ToTable("m06_linked_document");
        e.HasKey(x => new { x.TenantId, x.LinkId });
        e.Property(x => x.SourceModule).HasMaxLength(8);
        e.Property(x => x.DocumentType).HasMaxLength(32);
        e.Property(x => x.DocumentNumber).HasMaxLength(80);
        e.Property(x => x.Status).HasMaxLength(32);
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId, x.SourceModule, x.DocumentId }).IsUnique();
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
