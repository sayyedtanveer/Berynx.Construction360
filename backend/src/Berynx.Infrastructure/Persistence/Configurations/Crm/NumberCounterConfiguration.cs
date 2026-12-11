using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class NumberCounterConfiguration : IEntityTypeConfiguration<M04NumberCounter>
{
    public void Configure(EntityTypeBuilder<M04NumberCounter> e)
    {
        e.ToTable("m04_number_counter", table =>
            table.HasCheckConstraint("CK_m04_number_counter_values", "\"CalendarYear\" BETWEEN 2000 AND 2200 AND \"NextNumber\" > 0"));
        e.HasKey(x => new { x.TenantId, x.DocumentCode, x.CalendarYear });
        e.Property(x => x.DocumentCode).HasMaxLength(24);
    }
}
