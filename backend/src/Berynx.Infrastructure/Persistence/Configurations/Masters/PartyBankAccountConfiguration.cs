using Berynx.Domain.Masters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Berynx.Infrastructure.Persistence.Configurations.Masters;

public sealed class PartyBankAccountConfiguration : IEntityTypeConfiguration<M03PartyBankAccount>
{
    public void Configure(EntityTypeBuilder<M03PartyBankAccount> e)
    {
        e.ToTable("m03_party_bank_account");
        e.HasKey(x => new { x.TenantId, x.BankAccountId });
        e.Property(x => x.AccountHolder).HasMaxLength(200);
        e.Property(x => x.AccountNumberProtected).HasMaxLength(512);
        e.Property(x => x.Ifsc).HasMaxLength(11);
        e.HasOne<M03Party>().WithMany().HasForeignKey(x => new { x.TenantId, x.PartyId })
            .OnDelete(DeleteBehavior.Restrict);
        e.Property(x => x.Version).IsConcurrencyToken();
    }
}
