using Berynx.Domain.Masters;
using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class ConsentRecordConfiguration : IEntityTypeConfiguration<M17ConsentRecord>
{
    public void Configure(EntityTypeBuilder<M17ConsentRecord> e)
    {
        e.ToTable("m17_consent_record");
        e.HasKey(x => new { x.TenantId, x.ConsentId });
        e.Property(x => x.Channel).HasMaxLength(16);
        e.Property(x => x.Source).HasMaxLength(120);
        e.Property(x => x.Wording).HasMaxLength(1000);
        e.Property(x => x.OptOutSource).HasMaxLength(120);
        e.HasIndex(x => new { x.TenantId, x.ContactId, x.Channel }).IsUnique();
        e.HasOne<M03Contact>().WithMany()
            .HasForeignKey(x => new { x.TenantId, x.ContactId }).OnDelete(DeleteBehavior.Restrict);
    }
}
