using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17ConsentRecord : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid ConsentId { get; set; }
    public Guid ContactId { get; set; }
    public string Channel { get; set; } = "";
    public bool IsOptedIn { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    public string Source { get; set; } = "";
    public string Wording { get; set; } = "";
    public DateTimeOffset? OptedOutAt { get; set; }
    public string OptOutSource { get; set; } = "";
}
