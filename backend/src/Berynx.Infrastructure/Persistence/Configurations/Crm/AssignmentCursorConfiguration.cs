using Berynx.Domain.Crm;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Crm;

public sealed class AssignmentCursorConfiguration : IEntityTypeConfiguration<M04AssignmentCursor>
{
    public void Configure(EntityTypeBuilder<M04AssignmentCursor> e)
    {
        e.ToTable("m04_assignment_cursor");
        e.HasKey(x => new { x.TenantId, x.Source });
        e.Property(x => x.Source).HasMaxLength(24);
    }
}
