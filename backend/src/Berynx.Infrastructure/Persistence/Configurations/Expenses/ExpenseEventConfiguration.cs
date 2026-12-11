using Berynx.Domain.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Expenses;

public sealed class ExpenseEventConfiguration : IEntityTypeConfiguration<M14ExpenseEvent>
{
    public void Configure(EntityTypeBuilder<M14ExpenseEvent> e)
    {
        e.ToTable("m14_expense_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.Detail).HasMaxLength(1000);
        e.HasIndex(x => new { x.TenantId, x.ExpenseId, x.OccurredAt });
        e.HasOne<M14Expense>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ExpenseId }).OnDelete(DeleteBehavior.Restrict);
    }
}
