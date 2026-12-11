using Berynx.Application.Common;

namespace Berynx.Application.Promotion;

public interface IPromotionWriteStore
{
    Task<ApplicationResult> SaveCatalogueItemAsync(
        Guid tenantId, Guid actorUserId, M17CatalogueItemRequest request, CancellationToken ct);

    Task<ApplicationResult> SaveConsentAsync(
        Guid tenantId, Guid actorUserId, M17ConsentRequest request, string channel, CancellationToken ct);

    Task<ApplicationResult> CreateCampaignAsync(
        Guid tenantId, Guid actorUserId, M17CampaignCreateRequest request, CancellationToken ct);

    Task<ApplicationResult> CancelCampaignAsync(
        Guid tenantId, Guid actorUserId, Guid campaignId, M17CampaignActionRequest request, CancellationToken ct);

    Task<ApplicationResult> CreateTemplateAsync(
        Guid tenantId, Guid actorUserId, M17TemplateCreateRequest request, CancellationToken ct);

    Task<ApplicationResult> ApproveTemplateAsync(
        Guid tenantId, Guid actorUserId, Guid templateId, M17TemplateActionRequest request, CancellationToken ct);
}
