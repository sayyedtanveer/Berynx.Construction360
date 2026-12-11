using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03PartyBankAccount : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid BankAccountId { get; set; }
    public Guid PartyId { get; set; }
    public string AccountHolder { get; set; } = "";
    public string AccountNumberProtected { get; set; } = "";
    public string Ifsc { get; set; } = "";
    public string? BankName { get; set; }
    public bool IsPrimary { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
