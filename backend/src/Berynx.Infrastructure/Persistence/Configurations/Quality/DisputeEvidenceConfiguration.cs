using Berynx.Domain.Documents;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Quality;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Quality;

public sealed class DisputeEvidenceConfiguration : IEntityTypeConfiguration<M19DisputeEvidence>
{
    public void Configure(EntityTypeBuilder<M19DisputeEvidence> e)
    {
        e.ToTable("m19_dispute_evidence");
        e.HasKey(x => new { x.TenantId, x.EvidenceId });
        e.HasIndex(x => new { x.TenantId, x.DisputeId, x.AddedAt });
        e.HasIndex(x => new { x.TenantId, x.DisputeId, x.DocumentId }).IsUnique();
        e.HasOne<M19Dispute>().WithMany().HasForeignKey(x => new { x.TenantId, x.DisputeId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M18Document>().WithMany().HasForeignKey(x => new { x.TenantId, x.DocumentId }).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<M02User>().WithMany().HasForeignKey(x => new { x.TenantId, x.AddedByUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
