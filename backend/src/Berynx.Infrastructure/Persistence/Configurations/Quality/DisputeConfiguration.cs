using Berynx.Domain.Delivery;
using Berynx.Domain.DeliveryChallans;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Quality;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class DisputeConfiguration : IEntityTypeConfiguration<M19Dispute>
{
    public void Configure(EntityTypeBuilder<M19Dispute> e)
    {
        e.ToTable("m19_dispute", table =>
        {
            table.HasCheckConstraint("CK_m19_dispute_source", "\"SalesOrderId\" IS NOT NULL OR \"TripId\" IS NOT NULL OR \"ChallanId\" IS NOT NULL OR \"SampleId\" IS NOT NULL OR \"CustomerPartyId\" IS NOT NULL OR \"SupplierPartyId\" IS NOT NULL");
            table.HasCheckConstraint("CK_m19_dispute_status", "\"Status\" IN ('Open', 'Investigating', 'Resolved', 'Escalated', 'Rejected')");
        });
        e.HasKey(x => new { x.TenantId, x.DisputeId });
        e.Property(x => x.Type).HasMaxLength(24);
        e.Property(x => x.Description).HasMaxLength(2000);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.Resolution).HasMaxLength(500);
        e.Property(x => x.Version).IsConcurrencyToken();
        // financial resolution columns
        e.Property(x => x.ClaimedAmount).HasPrecision(18, 2);
        e.Property(x => x.SettledAmount).HasPrecision(18, 2);
        e.Property(x => x.ResolutionNotes).HasMaxLength(2000);
        e.HasIndex(x => new { x.TenantId, x.BranchId, x.Status, x.OpenedAt });
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.SampleId, x.Status });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPartyId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M08Trip>().WithMany().HasForeignKey(x => new { x.TenantId, x.TripId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M09DeliveryChallan>().WithMany().HasForeignKey(x => new { x.TenantId, x.ChallanId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M19QualitySample>().WithMany().HasForeignKey(x => new { x.TenantId, x.SampleId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.OwnerUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.OpenedByUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.ResolvedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
