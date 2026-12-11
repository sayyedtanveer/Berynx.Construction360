using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Promotion;
using Berynx.Domain.Masters;
using Berynx.Domain.Promotion;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Promotion;

public sealed class EfPromotionWriteStore(BerynxDbContext db) : IPromotionWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ApplicationResult> SaveCatalogueItemAsync(
        Guid tenantId, Guid actorUserId, M17CatalogueItemRequest request, CancellationToken ct)
    {
        if (!await db.Set<M03Product>().AnyAsync(x => x.ProductId == request.ProductId && x.IsActive, ct))
            return ApplicationResult.NotFound(new { detail = "Active tenant product was not found." });

        var item = await db.Set<M17CatalogueItem>().SingleOrDefaultAsync(x => x.ProductId == request.ProductId, ct);
        if (item is null)
        {
            item = new M17CatalogueItem
            {
                TenantId = tenantId,
                CatalogueItemId = Guid.NewGuid(),
                ProductId = request.ProductId
            };
            db.Add(item);
        }

        item.Description = request.Description?.Trim() ?? "";
        item.ImageReference = request.ImageReference?.Trim() ?? "";
        item.KeySpecs = request.KeySpecs?.Trim() ?? "";
        item.IndicativePrice = request.IndicativePrice;
        item.IsPublished = request.IsPublished;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        item.UpdatedByUserId = actorUserId;

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            CatalogueItemId = item.CatalogueItemId,
            EventType = "CatalogueUpdated",
            DetailJson = JsonSerializer.Serialize(new { item.ProductId, item.IsPublished }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { item.CatalogueItemId, item.ProductId, item.IsPublished });
    }

    public async Task<ApplicationResult> SaveConsentAsync(
        Guid tenantId, Guid actorUserId, M17ConsentRequest request, string channel, CancellationToken ct)
    {
        if (!await db.Set<M03Contact>().AnyAsync(x => x.ContactId == request.ContactId, ct))
            return ApplicationResult.NotFound(new { detail = "Contact was not found in this tenant." });

        var source = request.Source?.Trim() ?? "";
        var wording = request.Wording?.Trim() ?? "";
        var record = await db.Set<M17ConsentRecord>().SingleOrDefaultAsync(
            x => x.ContactId == request.ContactId && x.Channel == channel, ct);
        var isNew = record is null;
        record ??= new M17ConsentRecord
        {
            TenantId = tenantId,
            ConsentId = Guid.NewGuid(),
            ContactId = request.ContactId,
            Channel = channel
        };
        var before = new { record.IsOptedIn, record.OptedOutAt, record.Source, record.Wording };
        record.IsOptedIn = request.IsOptedIn;
        record.CapturedAt = DateTimeOffset.UtcNow;
        record.Source = source;
        record.Wording = wording;
        if (request.IsOptedIn)
        {
            record.OptedOutAt = null;
            record.OptOutSource = "";
        }
        else
        {
            record.OptedOutAt = DateTimeOffset.UtcNow;
            record.OptOutSource = source;
        }
        if (isNew) db.Add(record);

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            ConsentId = record.ConsentId,
            EventType = request.IsOptedIn ? "ConsentCaptured" : "ConsentOptedOut",
            DetailJson = JsonSerializer.Serialize(new { before, record.IsOptedIn, record.OptedOutAt, record.Source, record.Wording }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new
        {
            record.ConsentId,
            record.ContactId,
            record.Channel,
            record.IsOptedIn,
            record.CapturedAt,
            record.OptedOutAt
        });
    }

    public async Task<ApplicationResult> CreateCampaignAsync(
        Guid tenantId, Guid actorUserId, M17CampaignCreateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["name"] = ["Campaign name is required."] });

        var campaign = new M17Campaign
        {
            TenantId = tenantId,
            CampaignId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Channel = request.Channel,
            TemplateId = request.TemplateId,
            ScheduledAt = request.ScheduledAt,
            Status = request.ScheduledAt.HasValue ? "Scheduled" : "Draft",
            RecipientCount = request.Recipients?.Length ?? 0,
            CreatedByUserId = actorUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            Version = 1
        };
        db.Add(campaign);

        if (request.Recipients is { Length: > 0 })
        {
            foreach (var r in request.Recipients)
            {
                db.Add(new M17CampaignRecipient
                {
                    TenantId = tenantId,
                    RecipientId = Guid.NewGuid(),
                    CampaignId = campaign.CampaignId,
                    CustomerId = r.CustomerId,
                    ContactName = r.ContactName.Trim(),
                    ContactPhone = r.ContactPhone.Trim(),
                    Status = "Pending"
                });
            }
        }

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            EventType = "CampaignCreated",
            DetailJson = JsonSerializer.Serialize(new { campaign.CampaignId, campaign.Name, campaign.RecipientCount }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Created($"/api/v1/m17/campaigns/{campaign.CampaignId}", new { campaign.CampaignId, campaign.Name, campaign.Status });
    }

    public async Task<ApplicationResult> CancelCampaignAsync(
        Guid tenantId, Guid actorUserId, Guid campaignId, M17CampaignActionRequest request, CancellationToken ct)
    {
        var campaign = await db.Set<M17Campaign>().SingleOrDefaultAsync(x => x.CampaignId == campaignId, ct);
        if (campaign is null) return ApplicationResult.NotFound();
        if (campaign.Status is "Completed" or "Cancelled")
            return ApplicationResult.Conflict(new { detail = "Campaign is already completed or cancelled." });
        if (request.Version != campaign.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict — please reload the campaign." });

        campaign.Status = "Cancelled";
        campaign.Version++;

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            EventType = "CampaignCancelled",
            DetailJson = JsonSerializer.Serialize(new { campaign.CampaignId, request.Reason }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { campaign.CampaignId, campaign.Status, campaign.Version });
    }

    public async Task<ApplicationResult> CreateTemplateAsync(
        Guid tenantId, Guid actorUserId, M17TemplateCreateRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.BodyText))
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]> { ["template"] = ["Template name and body text are required."] });

        var exists = await db.Set<M17MessageTemplate>().AnyAsync(x => x.TenantId == tenantId && x.Name == request.Name.Trim(), ct);
        if (exists)
            return ApplicationResult.Conflict(new { detail = "A template with this name already exists." });

        var template = new M17MessageTemplate
        {
            TenantId = tenantId,
            TemplateId = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Channel = request.Channel,
            BodyText = request.BodyText.Trim(),
            HeaderText = request.HeaderText?.Trim(),
            FooterText = request.FooterText?.Trim(),
            Status = "Draft",
            CreatedByUserId = actorUserId,
            CreatedAt = DateTimeOffset.UtcNow,
            Version = 1
        };
        db.Add(template);

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            EventType = "TemplateCreated",
            DetailJson = JsonSerializer.Serialize(new { template.TemplateId, template.Name }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Created($"/api/v1/m17/templates/{template.TemplateId}", new { template.TemplateId, template.Name, template.Status });
    }

    public async Task<ApplicationResult> ApproveTemplateAsync(
        Guid tenantId, Guid actorUserId, Guid templateId, M17TemplateActionRequest request, CancellationToken ct)
    {
        var template = await db.Set<M17MessageTemplate>().SingleOrDefaultAsync(x => x.TemplateId == templateId, ct);
        if (template is null) return ApplicationResult.NotFound();
        if (template.Status != "Draft")
            return ApplicationResult.Conflict(new { detail = "Only draft templates can be approved or rejected." });
        if (request.Version != template.Version)
            return ApplicationResult.Conflict(new { detail = "Concurrency conflict — please reload the template." });

        if (string.IsNullOrWhiteSpace(request.RejectionReason))
        {
            template.Status = "Approved";
        }
        else
        {
            template.Status = "Rejected";
            template.RejectionReason = request.RejectionReason.Trim();
        }
        template.Version++;

        db.Add(new M17PromotionEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actorUserId,
            EventType = template.Status == "Approved" ? "TemplateApproved" : "TemplateRejected",
            DetailJson = JsonSerializer.Serialize(new { template.TemplateId, template.Status, template.RejectionReason }, Json),
            OccurredAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);

        return ApplicationResult.Ok(new { template.TemplateId, template.Status, template.Version });
    }
}
