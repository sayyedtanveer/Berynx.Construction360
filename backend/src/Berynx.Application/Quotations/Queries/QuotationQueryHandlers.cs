using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Quotations.Queries;

public sealed record ListQuotationsQuery(string? Q, string? Status, Guid? CustomerId, Guid? OwnerId, Guid? BranchId, int Page, int PageSize);
public sealed record GetQuotationDetailQuery(Guid QuotationId);
public sealed record GetCustomerQuotationsQuery(Guid CustomerId, int Page, int PageSize);
public sealed record GetQuotationPrintQuery(Guid QuotationId);
public sealed record GetPublicQuotationQuery(string Token);

public sealed class QuotationQueryHandlers(ITenantModuleAccess access, IQuotationsReadStore readStore)
{
    public async Task<object> Handle(ListQuotationsQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.view", ct);
        return await readStore.ListQuotations(
            user.UserId, query.Q, query.Status, query.CustomerId, query.OwnerId, query.BranchId,
            query.Page, query.PageSize, ct);
    }

    public async Task<ApplicationResult> Handle(GetQuotationDetailQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.view", ct);
        return await readStore.GetQuotationDetail(actor.UserId, query.QuotationId, ct);
    }

    public async Task<object> Handle(GetCustomerQuotationsQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.view", ct);
        return await readStore.GetCustomerHistory(user.UserId, query.CustomerId, query.Page, query.PageSize, ct);
    }

    public async Task<ApplicationResult> Handle(GetQuotationPrintQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.view", ct);
        return await readStore.GetPrintHtml(actor.UserId, query.QuotationId, ct);
    }

    public Task<ApplicationResult> Handle(GetPublicQuotationQuery query, CancellationToken ct) =>
        readStore.GetPublicQuotation(query.Token, ct);
}
