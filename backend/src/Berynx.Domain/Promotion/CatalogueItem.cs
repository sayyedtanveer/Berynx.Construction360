using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Promotion;

public sealed class M17CatalogueItem : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid CatalogueItemId { get; set; }
    public Guid ProductId { get; set; }
    public string Description { get; set; } = "";
    public string ImageReference { get; set; } = "";
    public string KeySpecs { get; set; } = "";
    public decimal? IndicativePrice { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid UpdatedByUserId { get; set; }
}
