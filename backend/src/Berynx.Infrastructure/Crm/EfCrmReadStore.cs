using Berynx.Application.Common;
using Berynx.Application.Crm;
using Berynx.Application.Tenancy;
using Berynx.Domain.Crm;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Crm;

public sealed class EfCrmReadStore(BerynxDbContext db, ITenantModuleAccess access) : ICrmReadStore
{
    public async Task<object> ListEnquiries(
        Guid userId, string? q, string? status, Guid? ownerId, Guid? branchId, Guid? customerId,
        int page, int pageSize, CancellationToken ct)
    {
        var query = await ScopedEnquiries(userId, ct);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(x => x.Status == status);
        if (ownerId is not null)
            query = query.Where(x => x.OwnerUserId == ownerId);
        if (branchId is not null)
            query = query.Where(x => x.BranchId == branchId);
        if (customerId is not null)
            query = query.Where(x => x.CustomerPartyId == customerId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var value = q.Trim();
            query = query.Where(x => x.Number.Contains(value) || x.Notes.Contains(value));
        }
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize is 0 ? 25 : pageSize, 1, 100);
        var total = await query.LongCountAsync(ct);
        var rows = await query.AsNoTracking().OrderByDescending(x => x.UpdatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new
            {
                x.EnquiryId, x.Number, x.Source, x.ContactId, x.CustomerPartyId, x.SiteId,
                x.BranchId, x.OwnerUserId, x.Status, x.Priority, x.RequiredBy, x.ExpectedValue,
                x.NextActionAt, x.FirstResponseDueAt, x.FirstRespondedAt, x.LostReason, x.Version,
                x.CreatedAt, x.UpdatedAt
            }).ToListAsync(ct);
        return new { page, pageSize, total, rows };
    }

    public async Task<ApplicationResult> GetEnquiryDetail(Guid userId, Guid enquiryId, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", userId,
                "m04.enquiries.view", enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        var lines = await db.Set<M04EnquiryLine>().AsNoTracking()
            .Where(x => x.EnquiryId == enquiryId).ToListAsync(ct);
        var activities = await db.Set<M04EnquiryActivity>().AsNoTracking()
            .Where(x => x.EnquiryId == enquiryId).OrderByDescending(x => x.At).Take(200).ToListAsync(ct);
        var followUps = await db.Set<M04FollowUp>().AsNoTracking()
            .Where(x => x.EnquiryId == enquiryId).OrderByDescending(x => x.DueAt).ToListAsync(ct);
        return ApplicationResult.Ok(new { enquiry, lines, activities, followUps });
    }

    public async Task<ApplicationResult> GetAssignmentHistory(Guid userId, Guid enquiryId, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", userId, "m04.enquiries.view",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        var rows = await db.Set<M04AssignmentAudit>().AsNoTracking()
            .Where(x => x.EnquiryId == enquiryId).OrderByDescending(x => x.At).ToListAsync(ct);
        return ApplicationResult.Ok(rows);
    }

    public async Task<object> ListFollowUps(Guid userId, string? bucket, CancellationToken ct)
    {
        var scopes = await access.Scopes(userId, "m04.enquiries.view", ct);
        var query = from followUp in db.Set<M04FollowUp>().AsNoTracking()
                    join enquiry in db.Set<M04Enquiry>().AsNoTracking()
                        on new { followUp.TenantId, followUp.EnquiryId } equals new { enquiry.TenantId, enquiry.EnquiryId }
                    where followUp.Status == "Pending"
                    select new { followUp, enquiry };
        if (!scopes.Any(x => x.ScopeType == "All"))
        {
            var branchIds = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
                .Select(x => x.ScopeId!.Value).ToArray();
            var own = scopes.Any(x => x.ScopeType == "Own");
            query = query.Where(x =>
                (own && x.enquiry.OwnerUserId == userId) ||
                (x.enquiry.BranchId != null && branchIds.Contains(x.enquiry.BranchId.Value)));
        }
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        query = bucket switch
        {
            "Overdue" => query.Where(x => x.followUp.DueAt < today),
            "Today" => query.Where(x => x.followUp.DueAt >= today && x.followUp.DueAt < today.AddDays(1)),
            "Upcoming" => query.Where(x => x.followUp.DueAt >= today.AddDays(1)),
            _ => query
        };
        return await query.OrderBy(x => x.followUp.DueAt).Take(250)
            .Select(x => new
            {
                x.followUp.FollowUpId, x.followUp.EnquiryId, x.enquiry.Number,
                x.followUp.OwnerUserId, x.followUp.DueAt, x.followUp.Action,
                x.enquiry.Status, x.enquiry.CustomerPartyId, x.enquiry.SiteId, x.enquiry.ContactId,
                x.followUp.Version
            }).ToListAsync(ct);
    }

    public async Task<object> GetAnalytics(Guid userId, DateOnly? from, DateOnly? to, Guid? ownerId, CancellationToken ct)
    {
        var query = await ScopedEnquiries(userId, ct);
        if (from is not null)
        {
            var start = new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(x => x.CreatedAt >= start);
        }
        if (to is not null)
        {
            var end = new DateTimeOffset(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            query = query.Where(x => x.CreatedAt < end);
        }
        if (ownerId is not null) query = query.Where(x => x.OwnerUserId == ownerId);
        var result = await query.GroupBy(x => new { x.Source, x.OwnerUserId, x.Status, x.LostReason })
            .Select(group => new
            {
                group.Key.Source, group.Key.OwnerUserId, group.Key.Status, group.Key.LostReason,
                Count = group.LongCount(), Value = group.Sum(x => x.ExpectedValue ?? 0m)
            }).ToListAsync(ct);
        return new { result, generatedAt = DateTimeOffset.UtcNow };
    }

    public async Task<object> ListAssignmentRules(CancellationToken ct) =>
        await db.Set<M04AssignmentRule>().AsNoTracking()
            .OrderBy(x => x.Priority).ThenBy(x => x.Source).ToListAsync(ct);

    private async Task<IQueryable<M04Enquiry>> ScopedEnquiries(Guid userId, CancellationToken ct)
    {
        var scopes = await access.Scopes(userId, "m04.enquiries.view", ct);
        if (scopes.Any(x => x.ScopeType == "All"))
            return db.Set<M04Enquiry>();
        var branchIds = scopes.Where(x => x.ScopeType == "Branch" && x.ScopeId is not null)
            .Select(x => x.ScopeId!.Value).ToArray();
        var own = scopes.Any(x => x.ScopeType == "Own");
        return db.Set<M04Enquiry>().Where(x =>
            (own && x.OwnerUserId == userId) ||
            (x.BranchId != null && branchIds.Contains(x.BranchId.Value)));
    }
}
