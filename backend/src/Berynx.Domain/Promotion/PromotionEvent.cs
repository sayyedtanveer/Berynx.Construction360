using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17PromotionEvent : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid EventId { get; set; }
    public Guid ActorUserId { get; set; }
    public Guid? ConsentId { get; set; }
    public Guid? CatalogueItemId { get; set; }
    public string EventType { get; set; } = "";
    public string DetailJson { get; set; } = "{}";
    public DateTimeOffset OccurredAt { get; set; }
}
