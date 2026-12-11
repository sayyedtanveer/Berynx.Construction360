using Berynx.Domain.Crm;
using Berynx.Domain.Masters;
using Berynx.Domain.Quotations;
using Berynx.Domain.SalesOrders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.SalesOrders;

public sealed class SalesOrderConfiguration : IEntityTypeConfiguration<M06SalesOrder>
{
    public void Configure(EntityTypeBuilder<M06SalesOrder> e)
    {
        e.ToTable("m06_sales_order", table =>
        {
            table.HasCheckConstraint("CK_m06_sales_order_status",
                "\"Status\" IN ('Draft','Pending approval','Confirmed','In fulfilment','Completed','Short-closed','On hold','Cancelled')");
            table.HasCheckConstraint("CK_m06_sales_order_type",
                "\"OrderType\" IN ('RMC','Material','Mixed')");
            table.HasCheckConstraint("CK_m06_sales_order_amounts",
                "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"ChargesTotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"Total\" >= 0");
        });
        e.HasKey(x => new { x.TenantId, x.SalesOrderId });
        e.Property(x => x.Number).HasMaxLength(40);
        e.Property(x => x.CustomerNameSnapshot).HasMaxLength(200);
        e.Property(x => x.SiteAddressSnapshot).HasMaxLength(2000);
        e.Property(x => x.CustomerPoNumber).HasMaxLength(100);
        e.Property(x => x.CustomerPoAttachmentReference).HasMaxLength(500);
        e.Property(x => x.SourceQuotationNumber).HasMaxLength(40);
        e.Property(x => x.OrderType).HasMaxLength(16);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.PaymentTermsSnapshot).HasMaxLength(2000);
        e.Property(x => x.DeliveryTermsSnapshot).HasMaxLength(2000);
        e.Property(x => x.Notes).HasMaxLength(4000);
        e.Property(x => x.ClosureReason).HasMaxLength(1000);
        e.Property(x => x.Subtotal).HasPrecision(18, 2);
        e.Property(x => x.DiscountTotal).HasPrecision(18, 2);
        e.Property(x => x.ChargesTotal).HasPrecision(18, 2);
        e.Property(x => x.TaxTotal).HasPrecision(18, 2);
        e.Property(x => x.Total).HasPrecision(18, 2);
        e.Property(x => x.EstimatedMarginPercent).HasPrecision(7, 4);
        e.Property(x => x.CreditStatus).HasMaxLength(24);
        e.Property(x => x.CostStatus).HasMaxLength(24);
        e.Property(x => x.CreditSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.ApprovalSnapshotJson).HasColumnType("jsonb");
        e.Property(x => x.ConfirmedPurchaseCostsJson).HasColumnType("jsonb");
        e.Property(x => x.IdempotencyKey).HasMaxLength(80);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Number }).IsUnique();
        e.HasIndex(x => new { x.TenantId, x.IdempotencyKey }).IsUnique()
            .HasFilter("\"IdempotencyKey\" <> ''");
        e.HasIndex(x => new { x.TenantId, x.Status, x.OrderDate, x.BranchId });
        e.HasIndex(x => new { x.TenantId, x.CustomerPartyId, x.Status });
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.CustomerPartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M03Site>().WithMany().HasForeignKey(x => new { x.TenantId, x.SiteId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M05Quotation>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceQuotationId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M04Enquiry>().WithMany().HasForeignKey(x => new { x.TenantId, x.SourceEnquiryId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
