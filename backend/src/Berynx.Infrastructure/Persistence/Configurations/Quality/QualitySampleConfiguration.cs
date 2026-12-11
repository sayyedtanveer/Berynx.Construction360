using Berynx.Domain.Delivery;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Quality;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class QualitySampleConfiguration : IEntityTypeConfiguration<M19QualitySample>
{
    public void Configure(EntityTypeBuilder<M19QualitySample> e)
    {
        e.ToTable("m19_quality_sample", table =>
            table.HasCheckConstraint("CK_m19_sample_cube_count", "\"CubeCount\" IN (3, 6)"));
        e.HasKey(x => new { x.TenantId, x.SampleId });
        e.Property(x => x.SampleNumber).HasMaxLength(32);
        e.Property(x => x.MaterialType).HasMaxLength(24);
        e.Property(x => x.GradeSnapshot).HasMaxLength(80);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.SampleNumber }).IsUnique();
        // lot/heat traceability columns
        e.Property(x => x.LotNumber).HasMaxLength(80);
        e.Property(x => x.HeatNumber).HasMaxLength(80);
        e.Property(x => x.BatchReference).HasMaxLength(120);
        e.Property(x => x.MaterialGrade).HasMaxLength(80);
        e.Property(x => x.MillCertificateReference).HasMaxLength(120);
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status, x.CastAt });
        e.HasIndex(x => new { x.TenantId, x.TripId, x.CreatedAt });
        e.HasOne<M08Trip>().WithMany().HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M08Pour>().WithMany().HasForeignKey(x => new { x.TenantId, x.PourId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderLineId }).HasPrincipalKey(x => new { x.TenantId, x.LineId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Product>().WithMany().HasForeignKey(x => new { x.TenantId, x.ProductId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.OwnerUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.CreatedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
