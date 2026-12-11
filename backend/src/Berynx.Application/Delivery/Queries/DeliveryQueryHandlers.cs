using Berynx.Application.Common;
using Berynx.Application.Documents;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Delivery.Queries;

public sealed record GetDispatchBoardQuery(DateOnly? Date, Guid? PlantId, Guid? BranchId);
public sealed record GetPourByIdQuery(Guid PourId);
public sealed record GetPendingEvidenceQuery;
public sealed record GetEvidenceReviewQuery(Guid TripId);
public sealed record GetEvidenceUploadPolicyQuery;
public sealed record GetPendingEvidenceScansQuery(Guid TripId);
public sealed record ServeEvidenceQuery(Guid TripId, Guid DocumentId, bool Download);

public sealed class GetDispatchBoardHandler(ITenantModuleAccess access, IDeliveryReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetDispatchBoardQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.dispatch.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m08.dispatch.view", ct);
        return ApplicationResult.Ok(await readStore.GetDispatchBoardAsync(
            actor.UserId, query.Date, query.PlantId, query.BranchId, scopes, ct));
    }
}

public sealed class GetPourByIdHandler(ITenantModuleAccess access, IDeliveryReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPourByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.dispatch.view", ct);
        var scopeCtx = await readStore.GetPourScopeAsync(query.PourId, ct);
        if (scopeCtx is null || !await access.CanAccess("M08", actor.UserId,
                "m08.dispatch.view", scopeCtx.BranchId, scopeCtx.PlantId, scopeCtx.CreatedByUserId, ct, write: false))
            return ApplicationResult.NotFound();

        var canViewCost = await access.CanAccess("M08", actor.UserId,
            "global.view_cost", scopeCtx.BranchId, scopeCtx.PlantId, scopeCtx.CreatedByUserId, ct, write: false);
        var detail = await readStore.GetPourDetailAsync(query.PourId, canViewCost, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }
}

public sealed class GetPendingEvidenceHandler(ITenantModuleAccess access, IDeliveryReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPendingEvidenceQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.evidence.review", ct);
        var scopes = await access.Scopes(actor.UserId, "m08.evidence.review", ct);
        return ApplicationResult.Ok(await readStore.GetPendingEvidenceAsync(actor.UserId, scopes, ct));
    }
}

public sealed class GetEvidenceReviewHandler(ITenantModuleAccess access, IDeliveryReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetEvidenceReviewQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.evidence.review", ct);
        var scopeCtx = await readStore.GetTripScopeAsync(query.TripId, ct);
        if (scopeCtx is null || !await access.CanAccess("M08", actor.UserId, "m08.evidence.review",
                scopeCtx.BranchId, scopeCtx.PlantId, scopeCtx.CreatedByUserId, ct, write: false))
            return ApplicationResult.NotFound();

        var detail = await readStore.GetEvidenceReviewAsync(query.TripId, ct);
        return detail is null ? ApplicationResult.NotFound() : ApplicationResult.Ok(detail);
    }
}

public sealed class GetEvidenceUploadPolicyHandler(ITenantModuleAccess access, IM18DocumentService documents)
{
    public async Task<ApplicationResult> HandleAsync(GetEvidenceUploadPolicyQuery _, CancellationToken ct)
    {
        await access.Require("M08", "m08.trips.update", ct);
        return ApplicationResult.Ok(documents.UploadPolicy);
    }
}

public sealed class GetPendingEvidenceScansHandler(
    ITenantModuleAccess access,
    IDeliveryReadStore readStore,
    IM18DocumentService documents)
{
    public async Task<ApplicationResult> HandleAsync(GetPendingEvidenceScansQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.update", ct);
        var scopeCtx = await readStore.GetTripScopeAsync(query.TripId, ct);
        if (scopeCtx is null || !await access.CanAccess("M08", actor.UserId, "m08.trips.update",
                scopeCtx.BranchId, scopeCtx.PlantId, scopeCtx.CreatedByUserId, ct))
            return ApplicationResult.NotFound();

        var items = await documents.GetPendingScansAsync(query.TripId, actor.UserId, ct);
        return ApplicationResult.Ok(new { items });
    }
}

public sealed class ServeEvidenceHandler(ITenantModuleAccess access, IDeliveryReadStore readStore)
{
    public async Task<M18DocumentContent?> HandleAsync(ServeEvidenceQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.evidence.review", ct);
        var scopeCtx = await readStore.GetTripScopeAsync(query.TripId, ct);
        if (scopeCtx is null || !await access.CanAccess("M08", actor.UserId, "m08.evidence.review",
                scopeCtx.BranchId, scopeCtx.PlantId, scopeCtx.CreatedByUserId, ct, write: false))
            return null;

        return await readStore.OpenEvidenceForReviewAsync(query.TripId, query.DocumentId, actor.UserId, query.Download, ct);
    }
}
