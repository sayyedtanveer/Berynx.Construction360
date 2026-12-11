using Berynx.Api.Common;
using Berynx.Application.Promotion;
using Berynx.Application.Promotion.Commands;
using Berynx.Application.Promotion.Queries;

namespace Berynx.Api.Promotion;

public static class CampaignEndpoints
{
    public static void MapCampaignEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/campaigns", async (string? status, PromotionQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListCampaignsQuery(status), ct)));

        api.MapGet("/campaigns/{campaignId:guid}", async (Guid campaignId, PromotionQueryHandlers handlers, CancellationToken ct) =>
        {
            var result = await handlers.Handle(new GetCampaignDetailQuery(campaignId), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });

        api.MapPost("/campaigns", async (M17CampaignCreateRequest request, PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateCampaignCommand(request), ct)).ToHttpResult());

        api.MapPost("/campaigns/{campaignId:guid}/cancel", async (Guid campaignId, M17CampaignActionRequest request, PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CancelCampaignCommand(campaignId, request), ct)).ToHttpResult());

        api.MapGet("/templates", async (string? status, PromotionQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListTemplatesQuery(status), ct)));

        api.MapPost("/templates", async (M17TemplateCreateRequest request, PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateTemplateCommand(request), ct)).ToHttpResult());

        api.MapPost("/templates/{templateId:guid}/approve", async (Guid templateId, M17TemplateActionRequest request, PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ApproveTemplateCommand(templateId, request), ct)).ToHttpResult());

        api.MapPost("/templates/{templateId:guid}/reject", async (Guid templateId, M17TemplateActionRequest request, PromotionCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new ApproveTemplateCommand(templateId, request), ct)).ToHttpResult());
    }
}
