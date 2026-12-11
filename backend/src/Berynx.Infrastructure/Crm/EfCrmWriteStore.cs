using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.Crm;
using Berynx.Application.Tenancy;
using Berynx.Domain.Crm;
using Berynx.Domain.Crm.Policies;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.SalesOrders;
using Berynx.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Crm;

public sealed class EfCrmWriteStore(
    BerynxDbContext db,
    ITenantModuleAccess access,
    OnboardingStore onboarding) : ICrmWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private sealed record EnquiryReferences(Guid? CustomerPartyId, Guid? SiteId,
        Guid? BranchId, string? RegionStateCode);

    public async Task<ApplicationResult> CreateEnquiry(
        Guid tenantId, M02User actor, EnquiryWrite request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var lockName = $"M04:{tenantId:N}:{request.IdempotencyKey.Trim()}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);
        var prior = await db.Set<M04Enquiry>().AsNoTracking().SingleOrDefaultAsync(
            x => x.IdempotencyKey == request.IdempotencyKey.Trim(), ct);
        if (prior is not null)
        {
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { enquiryId = prior.EnquiryId, prior.Number, prior.Version, duplicate = true });
        }

        var references = await ValidateReferences(request, ct);
        var duplicateRows = await FindDuplicates(request.ContactId, references.SiteId,
            request.Lines.Select(x => x.ProductId).Distinct().ToArray(), null, ct);
        if (duplicateRows.Count > 0 && !request.ConfirmDuplicate)
            return ApplicationResult.Conflict(new
            {
                detail = "A similar open enquiry exists for this contact, site and product within seven days.",
                duplicateWarning = true,
                duplicates = duplicateRows
            });

        var ownerId = request.OwnerUserId is { } chosen
            ? await ValidateRequestedOwner(actor, chosen, references.BranchId, ct)
            : await SelectOwner(tenantId, actor, request.Source,
                references.RegionStateCode, references.BranchId, ct);
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.create",
                references.BranchId, null, ownerId, ct, write: true) ||
            !await access.CanAccess("M04", actor.UserId, "m04.enquiries.view",
                references.BranchId, null, ownerId, ct, write: false))
            throw new UnauthorizedAccessException("The selected branch is outside your assignment scope.");

        var now = DateTimeOffset.UtcNow;
        var number = await CalendarDocumentNumbers.Assign(db, tenantId, CalendarDocument.Enquiry, now.Year, ct);
        var enquiry = new M04Enquiry
        {
            TenantId = tenantId,
            EnquiryId = Guid.NewGuid(),
            Number = number,
            Source = request.Source,
            ContactId = request.ContactId,
            CustomerPartyId = references.CustomerPartyId,
            SiteId = references.SiteId,
            BranchId = references.BranchId,
            OwnerUserId = ownerId,
            Status = "New",
            Priority = request.Priority,
            RequiredBy = request.RequiredBy,
            ExpectedValue = request.ExpectedValue,
            NextActionAt = request.NextActionAt,
            FirstResponseDueAt = now.AddMinutes(await FirstResponseSla(tenantId, ct)),
            Notes = request.Notes.Trim(),
            IdempotencyKey = request.IdempotencyKey.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Add(enquiry);
        db.AddRange(request.Lines.Select(line => new M04EnquiryLine
        {
            TenantId = tenantId,
            LineId = Guid.NewGuid(),
            EnquiryId = enquiry.EnquiryId,
            ProductId = line.ProductId,
            Quantity = line.Quantity,
            UnitCode = line.UnitCode.Trim(),
            RmcGrade = EnquiryWorkflowPolicy.Clean(line.RmcGrade),
            RmcSlumpBand = EnquiryWorkflowPolicy.Clean(line.RmcSlumpBand),
            RmcAdmixtureCode = EnquiryWorkflowPolicy.Clean(line.RmcAdmixtureCode),
            RmcPumpType = EnquiryWorkflowPolicy.Clean(line.RmcPumpType)
        }));
        db.Add(new M04FollowUp
        {
            TenantId = tenantId,
            FollowUpId = Guid.NewGuid(),
            EnquiryId = enquiry.EnquiryId,
            OwnerUserId = ownerId,
            DueAt = request.NextActionAt!.Value,
            Action = "Call",
            Status = "Pending"
        });
        db.Add(new M04EnquiryActivity
        {
            TenantId = tenantId,
            ActivityId = Guid.NewGuid(),
            EnquiryId = enquiry.EnquiryId,
            ActorUserId = actor.UserId,
            Kind = "Created",
            Channel = request.Source,
            Outcome = "Enquiry captured",
            At = now
        });
        AddAudit(tenantId, actor, "Enquiry created", "M04Enquiry",
            enquiry.EnquiryId, null, new { enquiry.Number, enquiry.Source, enquiry.CustomerPartyId });
        if (enquiry.CustomerPartyId is { } partyId)
            AddAudit(tenantId, actor, "Enquiry created", "M03Party",
                partyId, null, new { enquiry.EnquiryId, enquiry.Number });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m04/enquiries/{enquiry.EnquiryId}",
            new { enquiry.EnquiryId, enquiry.Number, enquiry.Version, duplicate = false });
    }

    public async Task<ApplicationResult> UpdateEnquiry(
        Guid tenantId, M02User actor, Guid enquiryId, EnquiryWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null)
            return ApplicationResult.NotFound();
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        if (enquiry.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The enquiry changed. Reload before editing." });
        if (enquiry.Status is "Won" or "Lost")
            throw new ValidationException("Closed enquiries cannot be edited.");
        var refs = await ValidateReferences(request, ct);
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                refs.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            throw new UnauthorizedAccessException("The target branch is outside your assignment scope.");
        var before = Snapshot(enquiry);
        var duplicateRows = await FindDuplicates(request.ContactId, refs.SiteId,
            request.Lines.Select(x => x.ProductId).Distinct().ToArray(), enquiryId, ct);
        if (duplicateRows.Count > 0 && !request.ConfirmDuplicate)
            return ApplicationResult.Conflict(new { duplicateWarning = true, duplicates = duplicateRows });

        enquiry.Source = request.Source;
        enquiry.ContactId = request.ContactId;
        enquiry.CustomerPartyId = refs.CustomerPartyId;
        enquiry.SiteId = refs.SiteId;
        enquiry.BranchId = refs.BranchId;
        enquiry.Priority = request.Priority;
        enquiry.RequiredBy = request.RequiredBy;
        enquiry.ExpectedValue = request.ExpectedValue;
        enquiry.NextActionAt = request.NextActionAt;
        enquiry.Notes = request.Notes.Trim();
        enquiry.UpdatedAt = DateTimeOffset.UtcNow;
        enquiry.Version++;
        db.RemoveRange(await db.Set<M04EnquiryLine>().Where(x => x.EnquiryId == enquiryId).ToListAsync(ct));
        var pendingFollowUps = await db.Set<M04FollowUp>()
            .Where(x => x.EnquiryId == enquiryId && x.Status == "Pending").ToListAsync(ct);
        foreach (var followUp in pendingFollowUps)
        {
            followUp.Status = "Cancelled";
            followUp.Version++;
        }
        db.Add(new M04FollowUp
        {
            TenantId = enquiry.TenantId,
            FollowUpId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            OwnerUserId = enquiry.OwnerUserId,
            DueAt = request.NextActionAt!.Value,
            Action = "Call",
            Status = "Pending"
        });
        db.AddRange(request.Lines.Select(line => new M04EnquiryLine
        {
            TenantId = tenantId,
            LineId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            ProductId = line.ProductId,
            Quantity = line.Quantity,
            UnitCode = line.UnitCode.Trim(),
            RmcGrade = EnquiryWorkflowPolicy.Clean(line.RmcGrade),
            RmcSlumpBand = EnquiryWorkflowPolicy.Clean(line.RmcSlumpBand),
            RmcAdmixtureCode = EnquiryWorkflowPolicy.Clean(line.RmcAdmixtureCode),
            RmcPumpType = EnquiryWorkflowPolicy.Clean(line.RmcPumpType)
        }));
        AddAudit(tenantId, actor, "Enquiry updated", "M04Enquiry", enquiryId, before, Snapshot(enquiry));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { enquiry.EnquiryId, enquiry.Number, enquiry.Version });
    }

    public async Task<ApplicationResult> ChangeStatus(
        M02User actor, Guid enquiryId, StatusWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        if (enquiry.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The enquiry changed. Reload before continuing." });
        if (request.Status == "Won")
        {
            if (request.SalesOrderId is not { } linkedOrderId)
                throw new ValidationException("An enquiry can be marked Won only with its persisted M06 sales order.");
            var linkedOrder = await db.Set<M06SalesOrder>().AsNoTracking().SingleOrDefaultAsync(
                x => x.SalesOrderId == linkedOrderId &&
                     x.CustomerPartyId == enquiry.CustomerPartyId &&
                     x.SourceEnquiryId == enquiryId, ct);
            if (linkedOrder is null || linkedOrder.Status is "Cancelled" or "Short-closed")
                throw new ValidationException("The linked order must be a live M06 order created from this enquiry.");
            if (enquiry.LinkedSalesOrderId is not null && enquiry.LinkedSalesOrderId != linkedOrderId)
                throw new ValidationException("The enquiry is already linked to a different sales order.");
            enquiry.LinkedSalesOrderId = linkedOrderId;
        }
        else if (request.SalesOrderId is not null)
        {
            throw new ValidationException("A sales order reference is only valid when marking the enquiry Won.");
        }
        if (request.Status == "Quotation Sent")
            throw new ValidationException("Only the M05 quotation issue action may update an enquiry to Quotation Sent.");
        if (!EnquiryWorkflowPolicy.OpenStatuses.Contains(enquiry.Status) ||
            !EnquiryWorkflowPolicy.IsAllowedTransition(enquiry.Status, request.Status))
            throw new ValidationException("This enquiry status transition is not allowed.");
        if (request.Status == "Lost" && (request.LostReason is null || !EnquiryWorkflowPolicy.LostReasons.Contains(request.LostReason)))
            throw new ValidationException("Select a valid loss reason.");
        if (request.Status != "Lost" && request.LostReason is not null)
            throw new ValidationException("A loss reason is only valid when closing as Lost.");
        var before = Snapshot(enquiry);
        enquiry.Status = request.Status;
        enquiry.LostReason = request.LostReason;
        if (request.Status is "Lost" or "Won") enquiry.NextActionAt = null;
        enquiry.UpdatedAt = DateTimeOffset.UtcNow;
        enquiry.Version++;
        db.Add(new M04EnquiryActivity
        {
            TenantId = enquiry.TenantId,
            ActivityId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            ActorUserId = actor.UserId,
            Kind = "StatusChanged",
            Channel = "",
            Outcome = request.Status,
            Notes = request.LostReason ?? "",
            At = DateTimeOffset.UtcNow
        });
        AddAudit(enquiry.TenantId, actor, "Enquiry status changed", "M04Enquiry",
            enquiryId, before, Snapshot(enquiry));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { enquiry.Status, enquiry.LostReason, enquiry.Version });
    }

    public async Task<ApplicationResult> AssignEnquiry(
        M02User actor, Guid enquiryId, AssignmentWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", actor.UserId, "m04.enquiries.assign",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        if (enquiry.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The enquiry changed. Reload before reassigning." });
        await ValidateOwner(request.OwnerUserId, ct);
        if (!await OwnerCanAccessBranch(request.OwnerUserId, enquiry.BranchId, ct))
            throw new ValidationException("The selected owner is not assigned to this branch.");
        var previous = enquiry.OwnerUserId;
        enquiry.OwnerUserId = request.OwnerUserId;
        enquiry.Version++;
        enquiry.UpdatedAt = DateTimeOffset.UtcNow;
        db.Add(new M04AssignmentAudit
        {
            TenantId = enquiry.TenantId,
            AssignmentAuditId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            PreviousOwnerUserId = previous,
            NewOwnerUserId = request.OwnerUserId,
            ActorUserId = actor.UserId,
            Reason = request.Reason.Trim(),
            At = DateTimeOffset.UtcNow
        });
        db.Add(new M02Notification
        {
            TenantId = enquiry.TenantId,
            NotificationId = Guid.NewGuid(),
            RecipientUserId = request.OwnerUserId,
            Kind = "M04EnquiryAssigned",
            EntityId = enquiryId,
            Payload = JsonSerializer.Serialize(new { enquiry.Number }, Json),
            CreatedAt = DateTimeOffset.UtcNow
        });
        AddAudit(enquiry.TenantId, actor, "Enquiry reassigned", "M04Enquiry",
            enquiryId, new { ownerUserId = previous }, new { ownerUserId = request.OwnerUserId, request.Reason });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { enquiry.EnquiryId, enquiry.OwnerUserId, enquiry.Version });
    }

    public async Task<ApplicationResult> AddActivity(
        M02User actor, Guid enquiryId, ActivityWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        var kind = request.Kind.Trim();
        if (kind is not ("Call" or "Message" or "Email" or "Meeting" or "Note" or "SiteVisit"))
            throw new ValidationException("Select a valid activity type.");
        var channel = request.Channel.Trim();
        if (channel is "WhatsApp" or "SMS" or "Email")
            await RequireConsent(enquiry.ContactId, channel, ct);
        if (enquiry.Status is not ("Won" or "Lost") && request.NextActionAt is null)
            throw new ValidationException("An open enquiry requires a next-action date after logging an outcome.");
        var now = DateTimeOffset.UtcNow;
        db.Add(new M04EnquiryActivity
        {
            TenantId = enquiry.TenantId,
            ActivityId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            ActorUserId = actor.UserId,
            Kind = kind,
            Channel = channel,
            Outcome = request.Outcome.Trim(),
            Notes = request.Notes.Trim(),
            At = now
        });
        if (enquiry.FirstRespondedAt is null)
            enquiry.FirstRespondedAt = now;
        if (enquiry.Status == "New")
            enquiry.Status = "Contacted";
        if (enquiry.Status is not ("Won" or "Lost") && request.NextActionAt is { } due)
        {
            enquiry.NextActionAt = due;
            db.Add(new M04FollowUp
            {
                TenantId = enquiry.TenantId,
                FollowUpId = Guid.NewGuid(),
                EnquiryId = enquiryId,
                OwnerUserId = enquiry.OwnerUserId,
                DueAt = due,
                Action = string.IsNullOrWhiteSpace(request.NextAction) ? "Call" : request.NextAction.Trim(),
                Status = "Pending"
            });
        }
        enquiry.UpdatedAt = now;
        enquiry.Version++;
        AddAudit(enquiry.TenantId, actor, "Enquiry activity logged", "M04Enquiry",
            enquiryId, null, new { kind, channel, outcome = request.Outcome, request.NextActionAt });
        if (enquiry.CustomerPartyId is { } partyId)
            AddAudit(enquiry.TenantId, actor, "Enquiry activity logged", "M03Party",
                partyId, null, new { enquiry.EnquiryId, kind, channel });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m04/enquiries/{enquiryId}",
            new { enquiry.EnquiryId, enquiry.FirstRespondedAt, enquiry.NextActionAt, enquiry.Version });
    }

    public async Task<ApplicationResult> CompleteFollowUp(
        M02User actor, Guid followUpId, FollowUpWrite request, CancellationToken ct)
    {
        var row = await db.Set<M04FollowUp>().SingleOrDefaultAsync(x => x.FollowUpId == followUpId, ct);
        if (row is null || row.Status != "Pending")
            return ApplicationResult.NotFound();
        var enquiry = await db.Set<M04Enquiry>().SingleAsync(x => x.EnquiryId == row.EnquiryId, ct);
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        if (row.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The follow-up changed. Reload before completing." });
        if (enquiry.Status is not ("Won" or "Lost") && request.NextActionAt <= DateTimeOffset.UtcNow)
            throw new ValidationException("Choose a future next-action date for this open enquiry.");
        row.Status = "Completed";
        row.CompletedAt = DateTimeOffset.UtcNow;
        row.Outcome = request.Outcome.Trim();
        row.Version++;
        if (enquiry.Status is not ("Won" or "Lost"))
        {
            enquiry.NextActionAt = request.NextActionAt;
            enquiry.UpdatedAt = DateTimeOffset.UtcNow;
            enquiry.Version++;
            db.Add(new M04FollowUp
            {
                TenantId = row.TenantId,
                FollowUpId = Guid.NewGuid(),
                EnquiryId = row.EnquiryId,
                OwnerUserId = enquiry.OwnerUserId,
                DueAt = request.NextActionAt,
                Action = request.NextAction.Trim(),
                Status = "Pending"
            });
        }
        db.Add(new M04EnquiryActivity
        {
            TenantId = row.TenantId,
            ActivityId = Guid.NewGuid(),
            EnquiryId = row.EnquiryId,
            ActorUserId = actor.UserId,
            Kind = "FollowUpCompleted",
            Outcome = row.Outcome ?? "",
            Notes = "",
            At = DateTimeOffset.UtcNow
        });
        AddAudit(row.TenantId, actor, "Follow-up completed", "M04Enquiry", row.EnquiryId,
            null, new { row.FollowUpId, row.Outcome, request.NextActionAt });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { row.FollowUpId, row.Status, row.Version, nextActionAt = enquiry.NextActionAt });
    }

    public async Task<ApplicationResult> CreateAssignmentRule(
        Guid tenantId, M02User actor, AssignmentRuleWrite request, CancellationToken ct)
    {
        await ValidateOwner(request.OwnerUserId, ct);
        if (!await OwnerCanAccessBranch(request.OwnerUserId, null, ct))
            throw new ValidationException("The assignment rule owner is not an active M04 sales user.");
        var row = new M04AssignmentRule
        {
            TenantId = tenantId,
            RuleId = Guid.NewGuid(),
            Source = request.Source,
            RegionStateCode = EnquiryWorkflowPolicy.NormalizeRegion(request.RegionStateCode),
            OwnerUserId = request.OwnerUserId,
            Priority = request.Priority,
            IsActive = request.IsActive
        };
        db.Add(row);
        AddAudit(tenantId, actor, "Enquiry assignment rule created",
            "M04AssignmentRule", row.RuleId, null, row);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Created($"/api/v1/m04/assignment-rules/{row.RuleId}", row);
    }

    public async Task<ApplicationResult> UpdateAssignmentRule(
        Guid tenantId, M02User actor, Guid ruleId, AssignmentRuleWrite request, CancellationToken ct)
    {
        var row = await db.Set<M04AssignmentRule>().SingleOrDefaultAsync(x => x.RuleId == ruleId, ct);
        if (row is null) return ApplicationResult.NotFound();
        if (row.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The assignment rule changed. Reload before saving." });
        await ValidateOwner(request.OwnerUserId, ct);
        if (!await OwnerCanAccessBranch(request.OwnerUserId, null, ct))
            throw new ValidationException("The assignment rule owner is not an active M04 sales user.");
        var before = new { row.Source, row.RegionStateCode, row.OwnerUserId, row.Priority, row.IsActive };
        row.Source = request.Source;
        row.RegionStateCode = EnquiryWorkflowPolicy.NormalizeRegion(request.RegionStateCode);
        row.OwnerUserId = request.OwnerUserId;
        row.Priority = request.Priority;
        row.IsActive = request.IsActive;
        row.Version++;
        AddAudit(tenantId, actor, "Enquiry assignment rule updated",
            "M04AssignmentRule", ruleId, before, row);
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(row);
    }

    public async Task<object> ReassignInactive(
        Guid tenantId, M02User actor, BulkReassignment[] requests, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        foreach (var request in requests)
        {
            var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == request.EnquiryId, ct)
                ?? throw new KeyNotFoundException("An enquiry was not found.");
            if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.assign",
                    enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
                throw new UnauthorizedAccessException("An enquiry is outside your branch assignment scope.");
            if (enquiry.Version != request.Version)
                throw new DbUpdateConcurrencyException("An enquiry changed. Reload the inactive-owner list.");
            var ownerActive = await db.Set<M02User>().AnyAsync(
                x => x.UserId == enquiry.OwnerUserId && x.Status == "Active", ct);
            if (ownerActive)
                throw new ValidationException("Bulk reassignment only accepts enquiries owned by deactivated users.");
            await ValidateOwner(request.NewOwnerUserId, ct);
            if (!await OwnerCanAccessBranch(request.NewOwnerUserId, enquiry.BranchId, ct))
                throw new ValidationException("The selected owner is not assigned to this branch.");
            var old = enquiry.OwnerUserId;
            enquiry.OwnerUserId = request.NewOwnerUserId;
            enquiry.Version++;
            enquiry.UpdatedAt = DateTimeOffset.UtcNow;
            db.Add(new M04AssignmentAudit
            {
                TenantId = tenantId,
                AssignmentAuditId = Guid.NewGuid(),
                EnquiryId = enquiry.EnquiryId,
                PreviousOwnerUserId = old,
                NewOwnerUserId = request.NewOwnerUserId,
                ActorUserId = actor.UserId,
                Reason = "Bulk reassignment of deactivated owner",
                At = DateTimeOffset.UtcNow
            });
        }
        AddAudit(tenantId, actor, "Inactive enquiry owners reassigned",
            "M04Enquiry", null, null, new { count = requests.Length });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new { reassigned = requests.Length };
    }

    public async Task<object> RefreshSlaNotifications(Guid tenantId, M02User actor, CancellationToken ct)
    {
        var candidates = await db.Set<M04Enquiry>().Where(x =>
                x.Status != "Won" && x.Status != "Lost" && x.FirstRespondedAt == null &&
                x.FirstResponseDueAt <= DateTimeOffset.UtcNow)
            .OrderBy(x => x.FirstResponseDueAt).Take(500).ToListAsync(ct);
        var managers = await (
            from user in db.Set<M02User>()
            join assignment in db.Set<M02UserRole>() on user.UserId equals assignment.UserId
            join grant in db.Set<M02RolePermission>() on assignment.RoleId equals grant.RoleId
            where user.Status == "Active" && grant.PermissionCode == "m04.enquiries.assign"
            select user.UserId
        ).Distinct().ToListAsync(ct);
        var sent = 0;
        foreach (var enquiry in candidates)
        {
            if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.assign",
                    enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
                continue;
            var inserted = await db.Database.SqlQuery<Guid>($"""
                INSERT INTO m04_sla_alert ("TenantId", "EnquiryId", "AlertedAt")
                VALUES ({tenantId}, {enquiry.EnquiryId}, {DateTimeOffset.UtcNow})
                ON CONFLICT ("TenantId", "EnquiryId") DO NOTHING
                RETURNING "EnquiryId" AS "Value"
                """).ToListAsync(ct);
            if (inserted.Count == 0) continue;
            foreach (var manager in managers)
                db.Add(new M02Notification
                {
                    TenantId = tenantId,
                    NotificationId = Guid.NewGuid(),
                    RecipientUserId = manager,
                    Kind = "M04FirstResponseSlaBreach",
                    EntityId = enquiry.EnquiryId,
                    Payload = JsonSerializer.Serialize(new { enquiry.Number, enquiry.OwnerUserId, enquiry.FirstResponseDueAt }, Json),
                    CreatedAt = DateTimeOffset.UtcNow
                });
            AddAudit(tenantId, actor, "First response SLA breached",
                "M04Enquiry", enquiry.EnquiryId, null, new { enquiry.Number, notifiedManagers = managers.Count });
            sent++;
        }
        await db.SaveChangesAsync(ct);
        return new { breaches = candidates.Count, managerNotifications = sent };
    }

    public async Task<ApplicationResult> ReopenLost(
        M02User actor, Guid enquiryId, StatusWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || !await access.CanAccess("M04", actor.UserId,
                "m04.enquiries.edit", enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            return ApplicationResult.NotFound();
        if (enquiry.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "The enquiry changed. Reload before reopening." });
        if (enquiry.Status != "Lost" ||
            request.Status is not ("New" or "Contacted" or "Follow-up" or "Negotiation" or "On hold") ||
            request.LostReason is not null || request.NextActionAt is null ||
            request.NextActionAt <= DateTimeOffset.UtcNow)
            throw new ValidationException("Reopen a lost enquiry to an open stage only after setting a future next-action date.");

        var before = Snapshot(enquiry);
        enquiry.Status = request.Status;
        enquiry.LostReason = null;
        enquiry.NextActionAt = request.NextActionAt;
        enquiry.UpdatedAt = DateTimeOffset.UtcNow;
        enquiry.Version++;
        db.Add(new M04FollowUp
        {
            TenantId = enquiry.TenantId,
            FollowUpId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            OwnerUserId = enquiry.OwnerUserId,
            DueAt = enquiry.NextActionAt.Value,
            Action = "Call",
            Status = "Pending"
        });
        db.Add(new M04EnquiryActivity
        {
            TenantId = enquiry.TenantId,
            ActivityId = Guid.NewGuid(),
            EnquiryId = enquiryId,
            ActorUserId = actor.UserId,
            Kind = "Reopened",
            Outcome = request.Status,
            Notes = "Lost enquiry reopened with a new follow-up.",
            At = enquiry.UpdatedAt
        });
        AddAudit(enquiry.TenantId, actor, "Lost enquiry reopened", "M04Enquiry",
            enquiryId, before, Snapshot(enquiry));
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { enquiry.EnquiryId, enquiry.Status, enquiry.NextActionAt, enquiry.Version });
    }

    private async Task<EnquiryReferences> ValidateReferences(EnquiryWrite request, CancellationToken ct)
    {
        var customerId = request.CustomerPartyId;
        if (request.ContactId is { } contactId)
        {
            var contact = await db.Set<M03Contact>().AsNoTracking().SingleOrDefaultAsync(
                x => x.ContactId == contactId && x.IsActive, ct)
                ?? throw new ValidationException("Choose an active M03 contact.");
            if (customerId is not null && customerId != contact.PartyId)
                throw new ValidationException("The contact does not belong to the selected customer.");
            if (request.SiteId is { } selectedSite && contact.SiteId is { } contactSite && selectedSite != contactSite)
                throw new ValidationException("The contact is associated with a different customer site.");
            customerId ??= contact.PartyId;
        }
        if (customerId is { } partyId &&
            (!await db.Set<M03Party>().AnyAsync(x => x.PartyId == partyId && x.IsActive, ct) ||
             !await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == partyId && x.RoleCode == "Customer", ct)))
            throw new ValidationException("Choose an active M03 customer.");

        M03Site? site = null;
        if (request.SiteId is { } siteId)
        {
            site = await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(
                x => x.SiteId == siteId && x.Status == "Active", ct)
                ?? throw new ValidationException("Choose an active M03 customer site.");
            if (customerId is null || site.CustomerPartyId != customerId)
                throw new ValidationException("The site must belong to the selected customer.");
        }
        if (customerId is null && request.ContactId is null)
            throw new ValidationException("Select a contact or customer.");
        if (request.Lines.Length == 0)
            throw new ValidationException("Add at least one product interest line.");
        foreach (var line in request.Lines)
        {
            if (line.Quantity <= 0 || decimal.Round(line.Quantity, 3) != line.Quantity)
                throw new ValidationException("Product quantities must be positive with up to three decimals.");
            var product = await db.Set<M03Product>().AsNoTracking().SingleOrDefaultAsync(
                x => x.ProductId == line.ProductId && x.IsActive, ct)
                ?? throw new ValidationException("Choose an active M03 product.");
            if (!string.Equals(product.BaseUnitCode, line.UnitCode.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Use the product's configured base unit.");
            if (product.Category == "RMC")
            {
                if (string.IsNullOrWhiteSpace(line.RmcGrade) ||
                    string.IsNullOrWhiteSpace(line.RmcSlumpBand) ||
                    string.IsNullOrWhiteSpace(line.RmcAdmixtureCode) ||
                    string.IsNullOrWhiteSpace(line.RmcPumpType))
                    throw new ValidationException("RMC enquiries require grade, slump, admixture and pump requirements.");
                var asOf = DateOnly.FromDateTime(DateTime.UtcNow);
                if (!await db.Set<M03RmcRateCard>().AnyAsync(x =>
                        x.ProductId == line.ProductId && x.Grade == line.RmcGrade &&
                        x.SlumpBand == line.RmcSlumpBand && x.AdmixtureCode == line.RmcAdmixtureCode &&
                        x.PumpType == line.RmcPumpType && x.IsActive && x.IsApproved &&
                        x.EffectiveFrom <= asOf && (x.EffectiveTo == null || x.EffectiveTo >= asOf), ct))
                    throw new ValidationException("No approved M03 RMC rate card matches this enquiry specification.");
            }
            else if (line.RmcGrade is not null || line.RmcSlumpBand is not null ||
                     line.RmcAdmixtureCode is not null || line.RmcPumpType is not null)
                throw new ValidationException("RMC grade and delivery requirements are valid only for RMC products.");
        }
        var branchId = site?.BranchId ?? request.BranchId;
        if (site?.BranchId is { } siteBranch && request.BranchId is { } requestedBranch && siteBranch != requestedBranch)
            throw new ValidationException("The selected site belongs to a different branch.");
        if (branchId is { } branchKey)
        {
            if (!OnboardingStore.Decode(await onboarding.Current()).Branches.Any(x => x.Id == branchKey))
                throw new ValidationException("Choose a branch configured for this tenant.");
        }
        return new(customerId, site?.SiteId, branchId, site?.StateCode);
    }

    private async Task<List<object>> FindDuplicates(
        Guid? contactId, Guid? siteId, Guid[] productIds, Guid? excludeId, CancellationToken ct)
    {
        if (contactId is null || siteId is null || productIds.Length == 0)
            return [];
        var since = DateTimeOffset.UtcNow.AddDays(-7);
        var rows = await (
            from enquiry in db.Set<M04Enquiry>().AsNoTracking()
            join line in db.Set<M04EnquiryLine>().AsNoTracking()
                on new { enquiry.TenantId, enquiry.EnquiryId } equals new { line.TenantId, line.EnquiryId }
            where enquiry.ContactId == contactId && enquiry.SiteId == siteId &&
                  enquiry.CreatedAt >= since && enquiry.Status != "Won" && enquiry.Status != "Lost" &&
                  (excludeId == null || enquiry.EnquiryId != excludeId) &&
                  productIds.Contains(line.ProductId)
            select new { enquiry.EnquiryId, enquiry.Number, line.ProductId, enquiry.Status }
        ).Distinct().ToListAsync(ct);
        return rows.Select(x => (object)x).ToList();
    }

    private async Task<Guid> SelectOwner(
        Guid tenantId, M02User actor, string source, string? region, Guid? branch, CancellationToken ct)
    {
        var rule = await db.Set<M04AssignmentRule>().AsNoTracking()
            .Where(x => x.IsActive && x.Source == source &&
                        (x.RegionStateCode == null || x.RegionStateCode == region))
            .OrderByDescending(x => x.RegionStateCode != null).ThenBy(x => x.Priority)
            .FirstOrDefaultAsync(ct);
        if (rule is not null)
        {
            await ValidateOwner(rule.OwnerUserId, ct);
            if (!await OwnerCanAccessBranch(rule.OwnerUserId, branch, ct))
                throw new ValidationException("The matching assignment rule owner is not assigned to the enquiry branch.");
            return rule.OwnerUserId;
        }
        var candidates = await (
            from user in db.Set<M02User>()
            join assignment in db.Set<M02UserRole>() on user.UserId equals assignment.UserId
            join grant in db.Set<M02RolePermission>() on assignment.RoleId equals grant.RoleId
            where user.Status == "Active" && grant.PermissionCode == "m04.enquiries.view"
            select user.UserId
        ).Distinct().OrderBy(x => x).ToListAsync(ct);
        if (branch is not null)
        {
            var eligible = new List<Guid>();
            foreach (var candidate in candidates)
                if (await OwnerCanAccessBranch(candidate, branch, ct))
                    eligible.Add(candidate);
            candidates = eligible;
        }
        if (candidates.Count == 0)
            return actor.UserId;
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO m04_assignment_cursor ("TenantId", "Source", "LastOwnerUserId")
            VALUES ({tenantId}, {source}, NULL)
            ON CONFLICT ("TenantId", "Source") DO NOTHING
            """, ct);
        var cursor = await db.Set<M04AssignmentCursor>().FromSqlInterpolated($"""
            SELECT * FROM m04_assignment_cursor
            WHERE "TenantId"={tenantId} AND "Source"={source}
            FOR UPDATE
            """).SingleAsync(ct);
        var index = cursor.LastOwnerUserId is { } last ? candidates.IndexOf(last) : -1;
        var ownerId = candidates[(index + 1) % candidates.Count];
        cursor.LastOwnerUserId = ownerId;
        await db.SaveChangesAsync(ct);
        return ownerId;
    }

    private async Task<Guid> ValidateRequestedOwner(
        M02User actor, Guid ownerId, Guid? branchId, CancellationToken ct)
    {
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.assign",
                branchId, null, ownerId, ct, write: true))
            throw new UnauthorizedAccessException("You cannot assign this enquiry.");
        await ValidateOwner(ownerId, ct);
        if (!await OwnerCanAccessBranch(ownerId, branchId, ct))
            throw new ValidationException("The selected owner is not assigned to this branch.");
        return ownerId;
    }

    private async Task ValidateOwner(Guid ownerId, CancellationToken ct)
    {
        var allowed = await (
            from user in db.Set<M02User>()
            join assignment in db.Set<M02UserRole>() on user.UserId equals assignment.UserId
            join grant in db.Set<M02RolePermission>() on assignment.RoleId equals grant.RoleId
            where user.UserId == ownerId && user.Status == "Active" &&
                  grant.PermissionCode == "m04.enquiries.view"
            select user.UserId
        ).AnyAsync(ct);
        if (!allowed)
            throw new ValidationException("Assign the enquiry to an active M04 sales user.");
    }

    private async Task<bool> OwnerCanAccessBranch(Guid ownerId, Guid? branchId, CancellationToken ct)
    {
        if (branchId is null)
            return true;
        var scopes = await access.Scopes(ownerId, "m04.enquiries.view", ct);
        return scopes.Any(x => x.ScopeType == "All" ||
                               x.ScopeType == "Branch" && x.ScopeId == branchId ||
                               x.ScopeType == "Own");
    }

    private async Task RequireConsent(Guid? contactId, string channel, CancellationToken ct)
    {
        if (contactId is null)
            throw new ValidationException("A contact with recorded consent is required for this channel.");
        var contact = await db.Set<M03Contact>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ContactId == contactId && x.IsActive, ct);
        var consent = channel switch
        {
            "WhatsApp" => contact?.WhatsAppConsent == true,
            "SMS" => contact?.SmsConsent == true,
            "Email" => contact?.EmailConsent == true,
            _ => true
        };
        if (!consent)
            throw new ValidationException($"The contact has not consented to {channel} communication.");
    }

    private async Task<int> FirstResponseSla(Guid tenantId, CancellationToken ct)
    {
        var tenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);
        return Math.Clamp(OnboardingStore.Decode(tenant).M04FirstResponseSlaMinutes, 1, 1440);
    }

    private static object Snapshot(M04Enquiry enquiry) => new
    {
        enquiry.Number, enquiry.Source, enquiry.ContactId, enquiry.CustomerPartyId, enquiry.SiteId,
        enquiry.BranchId, enquiry.OwnerUserId, enquiry.Status, enquiry.Priority, enquiry.RequiredBy,
        enquiry.ExpectedValue, enquiry.NextActionAt, enquiry.LostReason, enquiry.Version
    };

    private void AddAudit(Guid tenantId, M02User actor, string action,
        string entityType, Guid? entityId, object? before, object? after) =>
        db.Add(new M02AuditEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actor.UserId,
            ActorSubject = actor.IdentityUserId?.ToString("D") ?? actor.UserId.ToString("D"),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Before = JsonSerializer.Serialize(before ?? new { }, Json),
            After = JsonSerializer.Serialize(after ?? new { }, Json),
            At = DateTimeOffset.UtcNow
        });
}
