using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Crm.Queries;

public sealed record ListEnquiriesQuery(string? Q, string? Status, Guid? OwnerId, Guid? BranchId, Guid? CustomerId, int Page, int PageSize);
public sealed record GetEnquiryDetailQuery(Guid EnquiryId);
public sealed record GetAssignmentHistoryQuery(Guid EnquiryId);
public sealed record ListFollowUpsQuery(string? Bucket);
public sealed record GetCrmAnalyticsQuery(DateOnly? From, DateOnly? To, Guid? OwnerId);
public sealed record ListAssignmentRulesQuery;

public sealed class CrmQueryHandlers(ITenantModuleAccess access, ICrmReadStore readStore)
{
    public async Task<object> Handle(ListEnquiriesQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        return await readStore.ListEnquiries(
            user.UserId, query.Q, query.Status, query.OwnerId, query.BranchId, query.CustomerId,
            query.Page, query.PageSize, ct);
    }

    public async Task<ApplicationResult> Handle(GetEnquiryDetailQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        return await readStore.GetEnquiryDetail(user.UserId, query.EnquiryId, ct);
    }

    public async Task<ApplicationResult> Handle(GetAssignmentHistoryQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        return await readStore.GetAssignmentHistory(user.UserId, query.EnquiryId, ct);
    }

    public async Task<object> Handle(ListFollowUpsQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        return await readStore.ListFollowUps(user.UserId, query.Bucket, ct);
    }

    public async Task<object> Handle(GetCrmAnalyticsQuery query, CancellationToken ct)
    {
        var user = await access.CurrentUser(ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        return await readStore.GetAnalytics(user.UserId, query.From, query.To, query.OwnerId, ct);
    }

    public async Task<object> Handle(ListAssignmentRulesQuery query, CancellationToken ct)
    {
        await access.Require("M04", "m04.enquiries.assign", ct);
        return await readStore.ListAssignmentRules(ct);
    }
}
