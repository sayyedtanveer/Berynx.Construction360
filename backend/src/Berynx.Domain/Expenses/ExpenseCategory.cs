using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Expenses;

public sealed class M14ExpenseCategory : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Type { get; set; } = "Direct";
    public decimal? ApprovalThreshold { get; set; }
    public string ExpenseLedgerCode { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
