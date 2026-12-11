using Berynx.Domain.IdentityAccess;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.IdentityAccess;

public sealed class NotificationConfiguration : IEntityTypeConfiguration<M02Notification>
{
    public void Configure(EntityTypeBuilder<M02Notification> e)
    {
        e.ToTable("m02_notification");
        e.HasKey(x => new { x.TenantId, x.NotificationId });
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.RecipientUserId })
            .OnDelete(DeleteBehavior.Cascade);
        e.Property(x => x.Payload).HasColumnType("jsonb");
    }
}
