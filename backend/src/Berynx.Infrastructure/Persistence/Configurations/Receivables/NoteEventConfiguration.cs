using Berynx.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Receivables;

public sealed class NoteEventConfiguration : IEntityTypeConfiguration<M11NoteEvent>
{
    public void Configure(EntityTypeBuilder<M11NoteEvent> e)
    {
        e.ToTable("m11_note_event");
        e.HasKey(x => new { x.TenantId, x.EventId });
        e.Property(x => x.EventType).HasMaxLength(40);
        e.Property(x => x.DetailJson).HasColumnType("jsonb");
        e.HasIndex(x => new { x.TenantId, x.NoteId, x.OccurredAt });
        e.HasOne<M11Note>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.NoteId }).OnDelete(DeleteBehavior.Restrict);
    }
}
