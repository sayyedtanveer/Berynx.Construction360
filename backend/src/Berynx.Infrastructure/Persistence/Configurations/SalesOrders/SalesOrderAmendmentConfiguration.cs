using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderAmendmentConfiguration : IEntityTypeConfiguration<M06Amendment>
{
    public void Configure(EntityTypeBuilder<M06Amendment> e)
    {
        e.ToTable("m06_amendment", table =>
        {
            table.HasCheckConstraint("CK_m06_amendment_status",
                "\"Status\" IN ('Pending approval','Approved','Rejected','Cancelled')");
            table.HasCheckConstraint("CK_m06_amendment_revision", "\"RevisionNumber\" > 0");
        });
        e.HasKey(x => new { x.TenantId, x.AmendmentId });
        e.Property(x => x.Reason).HasMaxLength(1000);
        e.Property(x => x.BeforeSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.ProposedSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.Status).HasMaxLength(24);
        e.HasIndex(x => new { x.TenantId, x.SalesOrderId, x.RevisionNumber }).IsUnique();
        e.HasOne<M06SalesOrder>().WithMany().HasForeignKey(x => new { x.TenantId, x.SalesOrderId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
