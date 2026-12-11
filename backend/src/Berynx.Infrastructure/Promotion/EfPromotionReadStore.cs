using Berynx.Application.Promotion;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Promotion;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Promotion;

public sealed class EfPromotionReadStore(BerynxDbContext db) : IPromotionReadStore
{
    public async Task<IReadOnlyList<object>> ListCatalogueAsync(CancellationToken ct)
        => await (from item in db.Set<M17CatalogueItem>().AsNoTracking()
                  join product in db.Set<M03Product>().AsNoTracking()
                      on new { item.TenantId, item.ProductId } equals new { product.TenantId, product.ProductId }
                  orderby product.Name
                  select (object)new
                  {
                      item.CatalogueItemId, item.ProductId, product.Code, product.Name,
                      product.BaseUnitCode, item.Description, item.ImageReference,
                      item.KeySpecs, item.IndicativePrice, item.IsPublished, item.UpdatedAt
                  }).ToListAsync(ct);

    public async Task<IReadOnlyList<object>> ListConsentsAsync(Guid? contactId, CancellationToken ct)
    {
        var query = db.Set<M17ConsentRecord>().AsNoTracking();
        if (contactId.HasValue) query = query.Where(x => x.ContactId == contactId.Value);
        return await query.OrderByDescending(x => x.CapturedAt)
            .Select(x => (object)new
            {
                x.ConsentId, x.ContactId, x.Channel, x.IsOptedIn, x.CapturedAt,
                x.Source, x.Wording, x.OptedOutAt, x.OptOutSource
            }).ToListAsync(ct);
    }

    public async Task<object?> GetPublicCatalogueAsync(Guid tenantId, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().IgnoreQueryFilters()
            .SingleOrDefaultAsync(x => x.TenantId == tenantId, ct);
        if (tenant is null || tenant.CancelledAt is { } cancelled && cancelled.AddDays(30) <= DateTimeOffset.UtcNow)
            return null;

        var now = DateTimeOffset.UtcNow;
        var subscription = tenant.CurrentSubscriptionId is { } subscriptionId
            ? await db.Set<TenantSubscription>().IgnoreQueryFilters()
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SubscriptionId == subscriptionId, ct)
            : null;
        var subscriptionStatus = subscription is null
            ? tenant.Status
            : SubscriptionLifecycle.EffectiveStatus(subscription, now);
        if (subscriptionStatus is SubscriptionLifecycle.Suspended or SubscriptionLifecycle.Cancelled)
            return null;

        var entitled = await db.Set<TenantModuleEntitlement>().IgnoreQueryFilters()
            .AnyAsync(x => x.TenantId == tenantId && x.ModuleCode == "M17" && x.IsEnabled &&
                           x.EffectiveFrom <= now && (x.EffectiveUntil == null || x.EffectiveUntil > now), ct);
        if (!entitled) return null;

        var items = await (from item in db.Set<M17CatalogueItem>().IgnoreQueryFilters()
                           join product in db.Set<M03Product>().IgnoreQueryFilters()
                               on new { item.TenantId, item.ProductId } equals new { product.TenantId, product.ProductId }
                           where item.TenantId == tenantId && product.TenantId == tenantId &&
                                 item.IsPublished && product.IsActive
                           orderby product.Name
                           select new
                           {
                               product.Code, product.Name, product.Category, product.BaseUnitCode,
                               product.HsnCode, item.Description, item.KeySpecs
                           }).ToListAsync(ct);

        return new { tenant = tenant.Name, items };
    }

    public async Task<IReadOnlyList<object>> ListCampaignsAsync(string? status, CancellationToken ct)
    {
        var query = db.Set<M17Campaign>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        return await query.OrderByDescending(x => x.CreatedAt)
            .Select(x => (object)new
            {
                x.CampaignId, x.Name, x.Status, x.Channel, x.RecipientCount,
                x.SentCount, x.FailedCount, x.CreatedAt, x.ScheduledAt, x.SentAt, x.Version
            }).ToListAsync(ct);
    }

    public async Task<object?> GetCampaignDetailAsync(Guid campaignId, CancellationToken ct)
    {
        var campaign = await db.Set<M17Campaign>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.CampaignId == campaignId, ct);
        if (campaign is null) return null;

        var recipients = await db.Set<M17CampaignRecipient>().AsNoTracking()
            .Where(x => x.CampaignId == campaignId)
            .Select(x => new { x.RecipientId, x.CustomerId, x.ContactName, x.ContactPhone, x.Status, x.FailureReason, x.SentAt })
            .ToListAsync(ct);

        return new { campaign, recipients };
    }

    public async Task<IReadOnlyList<object>> ListTemplatesAsync(string? status, CancellationToken ct)
    {
        var query = db.Set<M17MessageTemplate>().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(x => x.Status == status);
        return await query.OrderBy(x => x.Name)
            .Select(x => (object)new
            {
                x.TemplateId, x.Name, x.Channel, x.HeaderText, x.BodyText, x.FooterText,
                x.Status, x.RejectionReason, x.CreatedAt, x.Version
            }).ToListAsync(ct);
    }
}
