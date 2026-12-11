using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class ApprovalRequestConfiguration : IEntityTypeConfiguration<M02ApprovalRequest>
{
    public void Configure(EntityTypeBuilder<M02ApprovalRequest> e)
    {
        e.ToTable("m02_approval_request");
        e.HasKey(x => new { x.TenantId, x.RequestId });
        e.HasOne<M02ApprovalRule>().WithMany().HasForeignKey(x => new { x.TenantId, x.RuleId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.RequesterUserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.OwnerUserId })
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.Property(x => x.Amount).HasPrecision(18, 2);
        e.Property(x => x.DiscountPercent).HasPrecision(9, 4);
        e.Property(x => x.MarginPercent).HasPrecision(9, 4);
        e.Property(x => x.Snapshot).HasColumnType("jsonb");
    }
}
