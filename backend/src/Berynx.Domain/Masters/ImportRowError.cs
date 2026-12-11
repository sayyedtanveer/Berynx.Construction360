using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03ImportRowError : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid RowErrorId { get; set; }
    public Guid BatchId { get; set; }
    public int RowNumber { get; set; }
    public string Message { get; set; } = "";
    public string RowJson { get; set; } = "{}";
}
