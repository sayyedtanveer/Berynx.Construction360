namespace Berynx.Application.Promotion;

public sealed record M17CatalogueItemRequest(
    Guid ProductId, string Description, string ImageReference, string KeySpecs,
    decimal? IndicativePrice, bool IsPublished);

public sealed record M17ConsentRequest(
    Guid ContactId, string Channel, bool IsOptedIn, string Source, string Wording);

// Campaign and template workflows (P1-M17-001)
public sealed record M17CampaignRecipientInput(Guid? CustomerId, string ContactName, string ContactPhone);
public sealed record M17CampaignCreateRequest(string Name, string Channel, Guid? TemplateId, DateTimeOffset? ScheduledAt, M17CampaignRecipientInput[] Recipients);
public sealed record M17CampaignActionRequest(long Version, string Reason);
public sealed record M17TemplateCreateRequest(string Name, string Channel, string BodyText, string? HeaderText, string? FooterText);
public sealed record M17TemplateActionRequest(long Version, string? RejectionReason = null);