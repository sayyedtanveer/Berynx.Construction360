namespace Berynx.Application.Promotion;

public interface IPromotionReadStore
{
    Task<IReadOnlyList<object>> ListCatalogueAsync(CancellationToken ct);
    Task<IReadOnlyList<object>> ListConsentsAsync(Guid? contactId, CancellationToken ct);
    Task<object?> GetPublicCatalogueAsync(Guid tenantId, CancellationToken ct);
    Task<IReadOnlyList<object>> ListCampaignsAsync(string? status, CancellationToken ct);
    Task<object?> GetCampaignDetailAsync(Guid campaignId, CancellationToken ct);
    Task<IReadOnlyList<object>> ListTemplatesAsync(string? status, CancellationToken ct);
}
