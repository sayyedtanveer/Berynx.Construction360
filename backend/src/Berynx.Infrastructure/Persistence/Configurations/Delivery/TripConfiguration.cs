using Berynx.Domain.Delivery;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Delivery;

public sealed class TripConfiguration : IEntityTypeConfiguration<M08Trip>
{
    public void Configure(EntityTypeBuilder<M08Trip> e)
    {
        e.ToTable("m08_trip", table =>
        {
            table.HasCheckConstraint("CK_m08_trip_quantities",
                "\"PlannedQuantity\" > 0 AND \"LoadedQuantity\" >= 0 AND \"DeliveredQuantity\" >= 0 AND \"ReturnedQuantity\" >= 0 AND \"WaitingMinutes\" >= 0 AND \"WaitingCharge\" >= 0 AND \"PartLoadCharge\" >= 0");
            table.HasCheckConstraint("CK_m08_trip_weights",
                "(\"GrossWeight\" IS NULL OR \"GrossWeight\" >= 0) AND (\"TareWeight\" IS NULL OR \"TareWeight\" >= 0) AND (\"NetWeight\" IS NULL OR \"NetWeight\" >= 0)");
            table.HasCheckConstraint("CK_m08_trip_supplier_transport",
                "(\"SupplierPurchaseOrderLineId\" IS NULL AND \"SupplierCarrierReference\" IS NULL) OR " +
                "(\"SupplierPurchaseOrderLineId\" IS NOT NULL AND NULLIF(btrim(\"SupplierCarrierReference\"), '') IS NOT NULL AND \"VehicleId\" IS NULL AND \"DriverId\" IS NULL)");
        });
        e.HasKey(x => new { x.TenantId, x.TripId });
        e.Property(x => x.Number).HasMaxLength(48);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.PlannedQuantity).HasPrecision(18, 3);
        e.Property(x => x.LoadedQuantity).HasPrecision(18, 3);
        e.Property(x => x.DeliveredQuantity).HasPrecision(18, 3);
        e.Property(x => x.ReturnedQuantity).HasPrecision(18, 3);
        e.Property(x => x.BatchSlipNumber).HasMaxLength(80);
        e.Property(x => x.LotOrHeatNumber).HasMaxLength(100);
        e.Property(x => x.MtcReference).HasMaxLength(500);
        e.Property(x => x.WeighbridgeSlipNumber).HasMaxLength(80);
        e.Property(x => x.GrossWeight).HasPrecision(18, 3);
        e.Property(x => x.TareWeight).HasPrecision(18, 3);
        e.Property(x => x.NetWeight).HasPrecision(18, 3);
        e.Property(x => x.ReceiverName).HasMaxLength(160);
        e.Property(x => x.ReceiverMobile).HasMaxLength(24);
        e.Property(x => x.SignatureReference).HasMaxLength(500);
        e.Property(x => x.PhotoReference).HasMaxLength(500);
        e.Property(x => x.EvidenceState).HasMaxLength(24);
        e.Property(x => x.EvidenceDecisionReason).HasMaxLength(1000);
        e.Property(x => x.ExceptionType).HasMaxLength(40);
        e.Property(x => x.ExceptionReason).HasMaxLength(1000);
        e.Property(x => x.WaitingMinutes).HasPrecision(18, 2);
        e.Property(x => x.WaitingCharge).HasPrecision(18, 2);
        e.Property(x => x.PartLoadCharge).HasPrecision(18, 2);
        e.Property(x => x.PurchaseRateSnapshot).HasPrecision(18, 4);
        e.Property(x => x.PurchaseCostSnapshot).HasPrecision(18, 2);
        e.Property(x => x.CostSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.IdempotencyKey).HasMaxLength(100);
        e.Property(x => x.SupplierCarrierReference).HasMaxLength(100);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.PourId, x.Status });
        e.HasIndex(x => new { x.TenantId, x.VehicleId, x.Status });
        e.HasIndex(x => new { x.TenantId, x.DriverId, x.Status });
        e.HasIndex(x => new { x.TenantId, x.SupplierPurchaseOrderLineId, x.Status });
        e.HasOne<M07PurchaseOrderLine>().WithMany().HasForeignKey(x => new { x.TenantId, x.SupplierPurchaseOrderLineId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ReceiverVerifiedByUserId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M08Pour>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PourId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Plant>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.PlantId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Vehicle>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.VehicleId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Driver>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.DriverId }).OnDelete(DeleteBehavior.Restrict);
    }
}
