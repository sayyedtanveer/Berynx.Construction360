using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Promotion.Policies;

namespace Berynx.Application.Promotion.Commands;

public sealed record SaveCatalogueItemCommand(M17CatalogueItemRequest Request);
public sealed record SaveConsentCommand(M17ConsentRequest Request);
public sealed record CreateCampaignCommand(M17CampaignCreateRequest Request);
public sealed record CancelCampaignCommand(Guid CampaignId, M17CampaignActionRequest Request);
public sealed record CreateTemplateCommand(M17TemplateCreateRequest Request);
public sealed record ApproveTemplateCommand(Guid TemplateId, M17TemplateActionRequest Request);

public sealed class PromotionCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IPromotionWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(SaveCatalogueItemCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        var request = command.Request;
        var description = request.Description?.Trim() ?? "";
        var imageReference = request.ImageReference?.Trim() ?? "";
        var keySpecs = request.KeySpecs?.Trim() ?? "";
        if (request.ProductId == Guid.Empty || description.Length > 2000 ||
            imageReference.Length > 500 || keySpecs.Length > 2000 ||
            request.IndicativePrice is < 0)
            throw new ValidationException("Catalogue entry is invalid.");
        return await writeStore.SaveCatalogueItemAsync(tenant.TenantId, actor.UserId, request, ct);
    }

    public async Task<ApplicationResult> Handle(SaveConsentCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.consent.manage", ct);
        var request = command.Request;
        var source = request.Source?.Trim() ?? "";
        var wording = request.Wording?.Trim() ?? "";
        if (request.ContactId == Guid.Empty || string.IsNullOrWhiteSpace(source) ||
            string.IsNullOrWhiteSpace(wording) || source.Length > 120 || wording.Length > 1000)
            throw new ValidationException("Consent source and exact wording are required.");
        var channel = PromotionPolicy.RequireChannel(request.Channel);
        return await writeStore.SaveConsentAsync(tenant.TenantId, actor.UserId, request, channel, ct);
    }

    public async Task<ApplicationResult> Handle(CreateCampaignCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await writeStore.CreateCampaignAsync(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CancelCampaignCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await writeStore.CancelCampaignAsync(tenant.TenantId, actor.UserId, command.CampaignId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateTemplateCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await writeStore.CreateTemplateAsync(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(ApproveTemplateCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M17", "m17.catalogue.manage", ct);
        return await writeStore.ApproveTemplateAsync(tenant.TenantId, actor.UserId, command.TemplateId, command.Request, ct);
    }
}
