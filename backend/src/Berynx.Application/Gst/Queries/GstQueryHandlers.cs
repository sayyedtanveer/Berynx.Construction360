using Berynx.Application.Tenancy;

namespace Berynx.Application.Gst.Queries;

public sealed record GetGstWorkspaceQuery(DateOnly PeriodStart);
public sealed record ExportGstr1Query(DateOnly PeriodStart);
public sealed record ExportPurchaseTaxQuery(DateOnly PeriodStart, int MaxRows);
public sealed record GetGstDocumentRegisterQuery(GstDocumentRegisterFilter Filter, int Page);
public sealed record ExportGstDocumentRegisterQuery(GstDocumentRegisterFilter Filter, int MaxRows);

public sealed class GstQueryHandlers(ITenantModuleAccess access, IGstReadStore readStore)
{
    public async Task<object> Handle(GetGstWorkspaceQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M13", "m13.gst.view", ct);
        return await readStore.GetWorkspace(actor.UserId, query.PeriodStart, ct);
    }

    public async Task<object> Handle(ExportGstr1Query query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M13", "m13.gst.view", ct);
        await access.Require("M13", "m13.gst.export", ct);
        return await readStore.ExportGstr1(actor.UserId, query.PeriodStart, ct);
    }

    public async Task<GstPurchaseTaxRow[]> Handle(ExportPurchaseTaxQuery query, CancellationToken ct)
    {
        await access.Require("M13", "m13.gst.view", ct);
        await access.Require("M13", "m13.gst.export", ct);
        var actor = await access.CurrentUser(ct);
        return await readStore.ExportPurchaseTax(actor.UserId, query.PeriodStart, query.MaxRows, ct);
    }

    public async Task<GstDocumentRegisterPage> Handle(GetGstDocumentRegisterQuery query, CancellationToken ct)
    {
        await access.Require("M13", "m13.gst.view", ct);
        var actor = await access.CurrentUser(ct);
        return await readStore.GetDocumentRegister(actor.UserId, query.Filter, query.Page, ct);
    }

    public async Task<GstDocumentRegisterExport> Handle(ExportGstDocumentRegisterQuery query, CancellationToken ct)
    {
        await access.Require("M13", "m13.gst.view", ct);
        await access.Require("M13", "m13.gst.export", ct);
        var actor = await access.CurrentUser(ct);
        return await readStore.ExportDocumentRegister(actor.UserId, query.Filter, query.MaxRows, ct);
    }
}
