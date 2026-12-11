using Berynx.Domain.Expenses;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Expenses;

public sealed class ExpenseCategoryConfiguration : IEntityTypeConfiguration<M14ExpenseCategory>
{
    public void Configure(EntityTypeBuilder<M14ExpenseCategory> e)
    {
        e.ToTable("m14_expense_category", table =>
            table.HasCheckConstraint("CK_m14_expense_category_type",
                "\"Type\" IN ('Direct','Indirect','Capital','Other income')"));
        e.HasKey(x => new { x.TenantId, x.CategoryId });
        e.Property(x => x.Name).HasMaxLength(120);
        e.Property(x => x.Type).HasMaxLength(24);
        e.Property(x => x.ExpenseLedgerCode).HasMaxLength(64);
        e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}
