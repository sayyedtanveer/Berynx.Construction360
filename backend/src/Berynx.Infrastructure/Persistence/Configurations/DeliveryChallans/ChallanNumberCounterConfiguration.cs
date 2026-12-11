using Berynx.Domain.DeliveryChallans;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.DeliveryChallans;

public sealed class ChallanNumberCounterConfiguration : IEntityTypeConfiguration<M09ChallanNumberCounter>
{
    public void Configure(EntityTypeBuilder<M09ChallanNumberCounter> e)
    {
        e.ToTable("m09_challan_number_counter", table =>
            table.HasCheckConstraint("CK_m09_challan_number_counter_values",
                "\"FinancialYearStart\" BETWEEN 2000 AND 2200 AND \"NextNumber\" > 0"));
        e.HasKey(x => new { x.TenantId, x.BranchId, x.DocumentCode, x.FinancialYearStart });
        e.Property(x => x.DocumentCode).HasMaxLength(32);
    }
}
