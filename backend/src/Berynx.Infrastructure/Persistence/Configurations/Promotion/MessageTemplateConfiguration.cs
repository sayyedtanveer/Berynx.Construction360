using Berynx.Domain.Promotion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Promotion;

public sealed class MessageTemplateConfiguration : IEntityTypeConfiguration<M17MessageTemplate>
{
    public void Configure(EntityTypeBuilder<M17MessageTemplate> e)
    {
        e.ToTable("m17_message_template");
        e.HasKey(x => new { x.TenantId, x.TemplateId });
        e.Property(x => x.Name).HasMaxLength(120);
        e.Property(x => x.Channel).HasMaxLength(24);
        e.Property(x => x.BodyText).HasMaxLength(4000);
        e.Property(x => x.HeaderText).HasMaxLength(200);
        e.Property(x => x.FooterText).HasMaxLength(200);
        e.Property(x => x.Status).HasMaxLength(24);
        e.Property(x => x.RejectionReason).HasMaxLength(500);
        e.Property(x => x.Version).IsConcurrencyToken();
        e.HasIndex(x => new { x.TenantId, x.Name }).IsUnique();
    }
}
