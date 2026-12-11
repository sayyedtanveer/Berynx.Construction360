using Berynx.Domain.Delivery;
using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Documents;

public sealed class DocumentConfiguration : IEntityTypeConfiguration<M18Document>
{
    public void Configure(EntityTypeBuilder<M18Document> e)
    {
        e.ToTable("m18_document", table =>
        {
            table.HasCheckConstraint("CK_m18_document_size", "\"SizeBytes\" > 0");
            table.HasCheckConstraint("CK_m18_document_version", "\"VersionNumber\" > 0");
            table.HasCheckConstraint("CK_m18_document_purpose", "\"Purpose\" IN ('Signature', 'Photo')");
            table.HasCheckConstraint("CK_m18_document_scan_status", "\"ScanStatus\" IN ('Pending', 'Clean', 'Rejected')");
            table.HasCheckConstraint("CK_m18_document_storage_status", "\"StorageStatus\" IN ('Quarantined', 'Available', 'Deleted')");
        });
        e.HasKey(x => new { x.TenantId, x.DocumentId });
        e.Property(x => x.Purpose).HasMaxLength(24);
        e.Property(x => x.OriginalFileName).HasMaxLength(120);
        e.Property(x => x.ContentType).HasMaxLength(100);
        e.Property(x => x.StorageKey).HasMaxLength(100);
        e.Property(x => x.ScanStatus).HasMaxLength(24);
        e.Property(x => x.StorageStatus).HasMaxLength(24);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.TripId, x.Purpose, x.VersionNumber }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.TripId, x.Purpose, x.IsCurrent })
            .IsUnique().HasFilter("\"IsCurrent\" = true");
        e.HasIndex(x => new { x.TenantId, x.UploadedAt });
        e.HasOne<M08Trip>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.UploadedByUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M18Document>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PreviousDocumentId }).OnDelete(DeleteBehavior.Restrict);
    }
}
