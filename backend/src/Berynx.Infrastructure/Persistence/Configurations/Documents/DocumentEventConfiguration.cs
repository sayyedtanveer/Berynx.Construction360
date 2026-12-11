using Berynx.Domain.Delivery;
using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Documents;

public sealed class DocumentEventConfiguration : IEntityTypeConfiguration<M18DocumentEvent>
{
    public void Configure(EntityTypeBuilder<M18DocumentEvent> e)
    {
        e.ToTable("m18_document_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.DocumentId, x.OccurredAt });
        e.HasIndex(x => new { x.TenantId, x.TripId, x.OccurredAt });
        e.HasOne<M18Document>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.DocumentId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ActorUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
