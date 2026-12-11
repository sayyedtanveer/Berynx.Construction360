using Berynx.Domain.Procurement;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Procurement;

public sealed class ProcurementNumberCounterConfiguration : IEntityTypeConfiguration<M07NumberCounter>
{
    public void Configure(EntityTypeBuilder<M07NumberCounter> e)
    {
        e.ToTable("m07_number_counter", table =>
            table.HasCheckConstraint("CK_m07_number_counter_values",
                "\"FinancialYearStart\" BETWEEN 2000 AND 2200 AND \"NextNumber\" > 0"));
        e.HasKey(x => new { x.TenantId, x.BranchId, x.DocumentCode, x.FinancialYearStart });
        e.Property(x => x.DocumentCode).HasMaxLength(32);
    }
}
