using Berynx.Domain.Accounting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Accounting;

public sealed class VoucherNumberCounterConfiguration : IEntityTypeConfiguration<M12VoucherNumberCounter>
{
    public void Configure(EntityTypeBuilder<M12VoucherNumberCounter> e)
    {
        e.ToTable("m12_voucher_number_counter", table =>
            table.HasCheckConstraint("CK_m12_voucher_number_counter_values",
                "\"CalendarYear\" BETWEEN 2000 AND 2200 AND \"NextNumber\" > 0"));
        e.HasKey(x => new { x.TenantId, x.BranchId, x.VoucherType, x.CalendarYear });
        e.Property(x => x.VoucherType).HasMaxLength(24);
    }
}
