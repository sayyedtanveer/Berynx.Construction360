using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Berynx.Application.Common;
using Berynx.Application.IdentityAccess;
using Berynx.Application.Masters;
using Berynx.Application.Quotations;
using Berynx.Application.Tenancy;
using Berynx.Domain.Crm;
using Berynx.Domain.IdentityAccess;
using Berynx.Domain.Masters;
using Berynx.Domain.Onboarding;
using Berynx.Domain.Quotations;
using Berynx.Domain.Quotations.Policies;
using Berynx.Infrastructure.Persistence;
using Berynx.Infrastructure.Procurement;
using Microsoft.EntityFrameworkCore;

namespace Berynx.Infrastructure.Quotations;

public sealed class EfQuotationsWriteStore(
    BerynxDbContext db,
    DbContextOptions<BerynxDbContext> dbOptions,
    ITenantModuleAccess access,
    IMasterService masters,
    IM02ApprovalEngine approvals,
    ITenantEntitlementService entitlements,
    IM05CustomerOtpProvider otpProvider) : IQuotationsWriteStore
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private sealed record PublicTenantScope(Guid TenantId) : ICurrentTenantContext;
    private sealed record BuiltLine(M05QuotationLine Line, bool BelowMinimum, decimal DiscountPercent);
    private sealed record BuiltQuote(
        M03Party Customer, M03Site? Site, M03Contact? Contact, Guid? BranchId,
        string PlaceOfSupply, string SellerGstin, string CompanyName,
        List<BuiltLine> Lines, List<M05QuotationCharge> Charges,
        decimal Subtotal, decimal DiscountTotal, decimal ChargesTotal, decimal TaxTotal, decimal Total,
        bool BelowMinimum, object RateComparisons);

    public async Task<ApplicationResult> CreateQuotation(
        Guid tenantId, M02User actor, QuoteWrite request, CancellationToken ct)
    {
        var idempotencyKey = request.IdempotencyKey.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var lockName = $"M05:{tenantId:N}:{idempotencyKey}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);
        var prior = await db.Set<M05Quotation>().AsNoTracking().SingleOrDefaultAsync(
            x => x.IdempotencyKey == idempotencyKey, ct);
        if (prior is not null)
        {
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { prior.QuotationId, prior.Number, prior.Status, prior.Version, duplicate = true });
        }
        var built = await Build(tenantId, request, ct);
        if (!await CanWrite(actor.UserId, "m05.quotations.create", built.BranchId, actor.UserId, ct))
            throw new UnauthorizedAccessException("The quotation branch is outside your assignment scope.");
        if (request.Lines.Any(x => x.Rate is not null) &&
            !await access.CanAccess("M05", actor.UserId, "m05.quotations.price_override",
                built.BranchId, null, actor.UserId, ct, write: true))
            throw new UnauthorizedAccessException("Manual quotation rates require price-override permission.");
        var now = DateTimeOffset.UtcNow;
        var quote = NewQuotation(request, built, tenantId, actor.UserId, now);
        quote.QuotationId = Guid.NewGuid();
        quote.SeriesId = Guid.NewGuid();
        quote.SourceEnquiryId = null;
        quote.RevisionNumber = 1;
        quote.IdempotencyKey = idempotencyKey;
        quote.RateComparisonJson = JsonSerializer.Serialize(built.RateComparisons, Json);
        quote.ApprovalSnapshotJson = JsonSerializer.Serialize(new
        {
            costStatus = "Unavailable",
            belowMinimumRate = built.BelowMinimum,
            snapshot = "Approval thresholds evaluated by M02 at submission."
        }, Json);
        db.Add(quote);
        db.AddRange(built.Lines.Select(x => CopyLine(x.Line, quote)));
        db.AddRange(built.Charges.Select(x => CopyCharge(x, quote)));
        await db.SaveChangesAsync(ct);
        var approvalId = await SubmitApprovalIfRequired(quote, built, actor, ct);
        quote.ApprovalRequestId = approvalId;
        quote.Status = approvalId is null ? "Approved" : "Pending approval";
        AddActivity(quote, actor.UserId, "Created", new { quote.Status, quote.Total, quote.Version });
        AddAudit(quote, actor, "Quotation created", new { quote.Number, quote.Total, quote.Status });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m05/quotations/{quote.QuotationId}",
            new { quote.QuotationId, quote.Status, quote.Total, quote.Version, duplicate = false });
    }

    public async Task<ApplicationResult> CreateFromEnquiry(
        Guid tenantId, M02User actor, Guid enquiryId, QuoteFromEnquiryWrite request, CancellationToken ct)
    {
        var enquiry = await db.Set<M04Enquiry>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
        if (enquiry is null || enquiry.Status is "Won" or "Lost" ||
            !await access.CanAccess("M04", actor.UserId, "m04.enquiries.view",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: false))
            return ApplicationResult.NotFound();
        var key = request.IdempotencyKey.Trim();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var lockName = $"M05:{tenantId:N}:{key}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", ct);
        var prior = await db.Set<M05Quotation>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdempotencyKey == key, ct);
        if (prior is not null)
        {
            await transaction.CommitAsync(ct);
            return ApplicationResult.Ok(new { prior.QuotationId, prior.Number, prior.Status, prior.Version, duplicate = true });
        }

        var enquiryLines = await db.Set<M04EnquiryLine>().AsNoTracking()
            .Where(x => x.EnquiryId == enquiryId).OrderBy(x => x.LineId).ToListAsync(ct);
        if (enquiryLines.Count == 0)
            throw new ValidationException("The enquiry has no product requirements to quote.");
        var write = new QuoteWrite(
            enquiry.CustomerPartyId ?? Guid.Empty, enquiry.SiteId, enquiry.ContactId,
            enquiry.BranchId, request.PriceBasis, request.ValidUntil, request.PaymentTermId,
            request.PlaceOfSupplyStateCode, request.DeliveryTerms, request.TermsAndConditions,
            request.InternalNotes,
            enquiryLines.Select(x => new LineWrite(x.ProductId, x.Quantity, x.UnitCode, null,
                request.DiscountPercent ?? 0m, x.RmcGrade, x.RmcSlumpBand,
                x.RmcAdmixtureCode, x.RmcPumpType)).ToArray(), [], key);
        var built = await Build(tenantId, write, ct);
        if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
            throw new UnauthorizedAccessException("You cannot create a quotation from this enquiry.");
        if (!await CanWrite(actor.UserId, "m05.quotations.create", built.BranchId, actor.UserId, ct))
            throw new UnauthorizedAccessException("The quotation branch is outside your assignment scope.");
        var now = DateTimeOffset.UtcNow;
        var quote = NewQuotation(write, built, tenantId, actor.UserId, now);
        quote.QuotationId = Guid.NewGuid();
        quote.SeriesId = Guid.NewGuid();
        quote.SourceEnquiryId = enquiryId;
        quote.IdempotencyKey = key;
        quote.RateComparisonJson = JsonSerializer.Serialize(built.RateComparisons, Json);
        quote.ApprovalSnapshotJson = JsonSerializer.Serialize(new
        {
            costStatus = "Unavailable",
            belowMinimumRate = built.BelowMinimum
        }, Json);
        db.Add(quote);
        db.AddRange(built.Lines.Select(x => CopyLine(x.Line, quote)));
        db.AddRange(built.Charges.Select(x => CopyCharge(x, quote)));
        await db.SaveChangesAsync(ct);
        quote.ApprovalRequestId = await SubmitApprovalIfRequired(quote, built, actor, ct);
        quote.Status = quote.ApprovalRequestId is null ? "Approved" : "Pending approval";
        AddActivity(quote, actor.UserId, "CreatedFromEnquiry",
            new { sourceEnquiryId = enquiryId, enquiry.Number, quote.Total, quote.Status });
        AddAudit(quote, actor, "Quotation created from enquiry",
            new { sourceEnquiryId = enquiryId, enquiry.Number, quote.Total });
        AddAudit(tenantId, actor, "Quotation created from enquiry", "M03Party",
            enquiry.CustomerPartyId, null, new { quotationId = quote.QuotationId, enquiryId, quote.Number });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m05/quotations/{quote.QuotationId}",
            new { quote.QuotationId, quote.SourceEnquiryId, quote.Status, quote.Total, quote.Version });
    }

    public async Task<ApplicationResult> UpdateDraft(
        Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct)
    {
        var quote = await db.Set<M05Quotation>().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quote is null || !await CanView(actor.UserId, quote, ct))
            return ApplicationResult.NotFound();
        if (!await CanWrite(actor.UserId, "m05.quotations.edit", quote.BranchId, quote.SalespersonUserId, ct))
            throw new UnauthorizedAccessException("The quotation is outside your edit scope.");
        if (quote.Status is not ("Draft" or "Approved") || quote.Version != request.Version)
            return ApplicationResult.Conflict(new { detail = "Only a current draft can be edited in place. Create a revision for an issued quotation." });
        if (quote.Status == "Approved" && quote.ApprovalRequestId is not null)
            throw new ValidationException("An approved quotation must be revised to preserve its approval snapshot.");
        var built = await Build(tenantId, request, ct);
        var before = new { quote.Status, quote.Total, quote.Version };
        ApplyQuote(quote, request, built);
        quote.Version++;
        quote.UpdatedAt = DateTimeOffset.UtcNow;
        quote.Status = "Draft";
        db.RemoveRange(await db.Set<M05QuotationLine>().Where(x => x.QuotationId == quotationId).ToListAsync(ct));
        db.RemoveRange(await db.Set<M05QuotationCharge>().Where(x => x.QuotationId == quotationId).ToListAsync(ct));
        db.AddRange(built.Lines.Select(x => CopyLine(x.Line, quote)));
        db.AddRange(built.Charges.Select(x => CopyCharge(x, quote)));
        quote.RateComparisonJson = JsonSerializer.Serialize(built.RateComparisons, Json);
        quote.ApprovalSnapshotJson = JsonSerializer.Serialize(new { costStatus = "Unavailable", belowMinimumRate = built.BelowMinimum }, Json);
        quote.ApprovalRequestId = await SubmitApprovalIfRequired(quote, built, actor, ct);
        quote.Status = quote.ApprovalRequestId is null ? "Approved" : "Pending approval";
        AddActivity(quote, actor.UserId, "Updated", new { before, quote.Status, quote.Total, quote.Version });
        AddAudit(quote, actor, "Quotation updated", new { before, quote.Status, quote.Total });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { quote.QuotationId, quote.Status, quote.Total, quote.Version });
    }

    public async Task<ApplicationResult> Revise(
        Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct)
    {
        var original = await db.Set<M05Quotation>().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (original is null || !await CanView(actor.UserId, original, ct))
            return ApplicationResult.NotFound();
        if (!await CanWrite(actor.UserId, "m05.quotations.edit", original.BranchId, original.SalespersonUserId, ct))
            throw new UnauthorizedAccessException("The quotation is outside your edit scope.");
        if (original.Version != request.Version ||
            original.Status is "Cancelled" or "Expired" or "Revised" or "Accepted" or "Rejected")
            return ApplicationResult.Conflict(new { detail = "Reload the active quotation before creating a revision." });
        var built = await Build(tenantId, request, ct);
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        original.Status = "Revised";
        original.IsActiveRevision = false;
        original.Version++;
        original.UpdatedAt = now;
        var oldLinks = await db.Set<M05QuotationLink>()
            .Where(x => x.QuotationId == original.QuotationId && x.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var link in oldLinks) link.RevokedAt = now;
        var revision = NewQuotation(request, built, tenantId, actor.UserId, now);
        revision.QuotationId = Guid.NewGuid();
        revision.SeriesId = original.SeriesId;
        revision.RevisionNumber = original.RevisionNumber + 1;
        revision.Number = original.Number is null ? null : $"{original.Number}-R{revision.RevisionNumber}";
        revision.SourceEnquiryId = original.SourceEnquiryId;
        revision.IdempotencyKey = $"revision:{original.SeriesId:N}:{revision.RevisionNumber}";
        revision.RateComparisonJson = JsonSerializer.Serialize(built.RateComparisons, Json);
        revision.ApprovalSnapshotJson = JsonSerializer.Serialize(new { costStatus = "Unavailable", belowMinimumRate = built.BelowMinimum }, Json);
        db.Add(revision);
        db.AddRange(built.Lines.Select(x => CopyLine(x.Line, revision)));
        db.AddRange(built.Charges.Select(x => CopyCharge(x, revision)));
        await db.SaveChangesAsync(ct);
        revision.ApprovalRequestId = await SubmitApprovalIfRequired(revision, built, actor, ct);
        revision.Status = revision.ApprovalRequestId is null ? "Approved" : "Pending approval";
        AddActivity(original, actor.UserId, "Superseded", new { revisionId = revision.QuotationId, revision.RevisionNumber });
        AddActivity(revision, actor.UserId, "RevisionCreated",
            new { previousQuotationId = original.QuotationId, revision.RevisionNumber, revision.Total });
        AddAudit(revision, actor, "Quotation revision created",
            new { previousQuotationId = original.QuotationId, revision.RevisionNumber, revision.Total });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Created($"/api/v1/m05/quotations/{revision.QuotationId}",
            new { revision.QuotationId, revision.Number, revision.RevisionNumber, revision.Status, revision.Total });
    }

    public async Task<ApplicationResult> Clone(
        Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct)
    {
        var source = await db.Set<M05Quotation>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (source is null || !await CanView(actor.UserId, source, ct))
            return ApplicationResult.NotFound();
        if (request.CustomerPartyId != source.CustomerPartyId ||
            request.SiteId != source.SiteId || request.ContactId != source.ContactId)
            throw new ValidationException("A clone must preserve its source customer, site and contact.");
        var cloneRequest = request with { IdempotencyKey = request.IdempotencyKey.Trim() };
        return await CreateQuotation(tenantId, actor, cloneRequest, ct);
    }

    public async Task<ApplicationResult> Issue(
        Guid tenantId, M02User actor, Guid quotationId, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var quote = await db.Set<M05Quotation>().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quote is null || !await CanView(actor.UserId, quote, ct))
            return ApplicationResult.NotFound();
        if (!await CanWrite(actor.UserId, "m05.quotations.issue", quote.BranchId, quote.SalespersonUserId, ct))
            throw new UnauthorizedAccessException("The quotation is outside your issue scope.");
        if (quote.Status == "Sent")
            return ApplicationResult.Ok(new { quote.QuotationId, quote.Number, quote.Status, duplicate = true });
        if (quote.ApprovalRequestId is { } approvalId)
        {
            var approval = await db.Set<M02ApprovalRequest>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.RequestId == approvalId, ct);
            if (approval?.Status != "Approved")
                return ApplicationResult.Conflict(new { detail = "The M02 approval must be completed before issue." });
            quote.Status = "Approved";
        }
        if (quote.Status != "Approved")
            return ApplicationResult.Conflict(new { detail = "Only an approved quotation can be issued." });
        if (quote.ValidUntil < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            quote.Status = "Expired";
            quote.UpdatedAt = DateTimeOffset.UtcNow;
            quote.Version++;
            AddActivity(quote, actor.UserId, "Expired", new { quote.ValidUntil });
            AddAudit(quote, actor, "Quotation expired", new { quote.ValidUntil });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return ApplicationResult.Conflict(new { detail = "The quotation validity date has passed. It was marked expired; create a revision to revalidate." });
        }

        var now = DateTimeOffset.UtcNow;
        quote.Number ??= await CalendarDocumentNumbers.Assign(db, tenantId, CalendarDocument.Quotation, now.Year, ct);
        quote.Status = "Sent";
        quote.IssuedAt = now;
        quote.UpdatedAt = now;
        quote.Version++;
        var token = QuotationPolicy.NewToken();
        db.Add(new M05QuotationLink
        {
            TenantId = tenantId,
            LinkId = Guid.NewGuid(),
            QuotationId = quote.QuotationId,
            TokenHash = QuotationPolicy.HashToken(token),
            CreatedAt = now,
            ExpiresAt = now.AddDays(30)
        });
        AddActivity(quote, actor.UserId, "Issued", new { quote.Number, quote.ValidUntil });
        AddAudit(quote, actor, "Quotation issued", new { quote.Number, quote.Total });
        if (quote.SourceEnquiryId is { } enquiryId)
        {
            await access.Require("M04", "m04.enquiries.edit", ct);
            var enquiry = await db.Set<M04Enquiry>().SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct)
                ?? throw new ValidationException("The source enquiry is no longer available.");
            if (!await access.CanAccess("M04", actor.UserId, "m04.enquiries.edit",
                    enquiry.BranchId, null, enquiry.OwnerUserId, ct, write: true))
                throw new UnauthorizedAccessException("You cannot update the source enquiry.");
            if (enquiry.Status is not ("Won" or "Lost"))
            {
                enquiry.Status = "Quotation Sent";
                enquiry.UpdatedAt = now;
                enquiry.Version++;
                db.Add(new M04EnquiryActivity
                {
                    TenantId = tenantId,
                    ActivityId = Guid.NewGuid(),
                    EnquiryId = enquiryId,
                    ActorUserId = actor.UserId,
                    Kind = "QuotationIssued",
                    Outcome = quote.Number ?? "",
                    Notes = $"Quotation {quote.Number} issued.",
                    At = now
                });
                db.Add(new M02AuditEvent
                {
                    TenantId = tenantId,
                    EventId = Guid.NewGuid(),
                    ActorUserId = actor.UserId,
                    ActorSubject = actor.ProviderSubject ?? actor.UserId.ToString(),
                    Action = "Quotation issued",
                    EntityType = "M03Party",
                    EntityId = quote.CustomerPartyId,
                    Before = "{}",
                    After = JsonSerializer.Serialize(new
                    {
                        quote.QuotationId, quote.Number, sourceEnquiryId = enquiryId
                    }, Json),
                    At = now
                });
            }
        }
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return ApplicationResult.Ok(new
        {
            quote.QuotationId,
            quote.Number,
            quote.Status,
            customerLink = $"/public/quotes/{token}",
            deliveryStatus = "link-created-not-delivered",
            quote.Version
        });
    }

    public async Task<ApplicationResult> Cancel(M02User actor, Guid quotationId, CancellationToken ct)
    {
        var quote = await db.Set<M05Quotation>().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quote is null || !await CanView(actor.UserId, quote, ct))
            return ApplicationResult.NotFound();
        if (!await CanWrite(actor.UserId, "m05.quotations.cancel", quote.BranchId, quote.SalespersonUserId, ct))
            throw new UnauthorizedAccessException("The quotation is outside your cancel scope.");
        if (quote.Status is "Accepted" or "Rejected" or "Cancelled" or "Revised")
            return ApplicationResult.Conflict(new { detail = "This quotation cannot be cancelled in its current state." });
        quote.Status = "Cancelled";
        quote.CancelledAt = DateTimeOffset.UtcNow;
        quote.UpdatedAt = DateTimeOffset.UtcNow;
        quote.Version++;
        var links = await db.Set<M05QuotationLink>().Where(x => x.QuotationId == quotationId && x.RevokedAt == null).ToListAsync(ct);
        foreach (var link in links) link.RevokedAt = quote.CancelledAt;
        AddActivity(quote, actor.UserId, "Cancelled", new { quote.Version });
        AddAudit(quote, actor, "Quotation cancelled", new { quote.Version });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { quote.QuotationId, quote.Status, quote.Version });
    }

    public async Task<ApplicationResult> OpenWhatsAppShare(M02User actor, Guid quotationId, CancellationToken ct)
    {
        var quote = await db.Set<M05Quotation>().AsNoTracking().SingleOrDefaultAsync(x => x.QuotationId == quotationId, ct);
        if (quote is null || !await CanWrite(actor.UserId, "m05.quotations.issue", quote.BranchId, quote.SalespersonUserId, ct))
            return ApplicationResult.NotFound();
        var now = DateTimeOffset.UtcNow;
        if (quote.Status != "Sent" || !quote.IsActiveRevision || quote.ValidUntil < DateOnly.FromDateTime(now.UtcDateTime))
            return ApplicationResult.Gone();
        var contact = await db.Set<M03Contact>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.ContactId == quote.ContactId && x.PartyId == quote.CustomerPartyId && x.IsActive && x.WhatsAppConsent, ct);
        var mobile = contact?.Mobile?.Trim() ?? "";
        if (mobile.Any(x => !char.IsAsciiDigit(x) && x is not ('+' or ' ' or '-' or '(' or ')')))
            throw new ValidationException("Use a verified international mobile number for the consenting quotation contact.");
        var digits = new string(mobile.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length == 10 && !mobile.StartsWith('+') && digits[0] is >= '6' and <= '9')
            digits = "91" + digits;
        if (digits.Length is < 8 or > 15 || digits[0] == '0' ||
            !mobile.StartsWith('+') && (digits.Length != 12 || !digits.StartsWith("91", StringComparison.Ordinal)))
            throw new ValidationException("A consenting quotation contact with a valid mobile number is required.");
        var token = QuotationPolicy.NewToken();
        db.Add(new M05QuotationLink
        {
            TenantId = quote.TenantId, LinkId = Guid.NewGuid(), QuotationId = quote.QuotationId,
            TokenHash = QuotationPolicy.HashToken(token), CreatedAt = now, ExpiresAt = now.AddDays(30)
        });
        AddAudit(quote, actor, "Share opened", new { channel = "WhatsApp", contactId = contact!.ContactId });
        await db.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { mobile = digits, customerLink = $"/public/quotes/{token}" });
    }

    public async Task<ApplicationResult> SendPublicOtp(string token, PublicOtpRequest request, CancellationToken ct)
    {
        if (!otpProvider.IsConfigured)
            return ApplicationResult.ServiceUnavailable("Customer OTP unavailable",
                "Customer OTP verification is not configured; no code was sent.");
        var link = await PublicLink(token, ct);
        if (link is null) return ApplicationResult.NotFound();
        await entitlements.RequirePublicModule(link.TenantId, "M05", write: true, cancellationToken: ct);
        var sent = await otpProvider.Send(link.TenantId, link.QuotationId, request.Mobile.Trim(), ct);
        return sent
            ? ApplicationResult.Accepted("", null)
            : ApplicationResult.ServiceUnavailable("OTP delivery failed", "OTP delivery was not confirmed.");
    }

    public async Task<ApplicationResult> RecordPublicDecision(
        string token, PublicDecisionRequest request, CancellationToken ct)
    {
        if (!otpProvider.IsConfigured)
            return ApplicationResult.ServiceUnavailable("Customer OTP unavailable",
                "Customer OTP verification is not configured; no decision was recorded.");
        var link = await PublicLink(token, ct);
        if (link is null) return ApplicationResult.NotFound();
        await entitlements.RequirePublicModule(link.TenantId, "M05", write: true, cancellationToken: ct);
        if (!await otpProvider.Verify(link.TenantId, link.QuotationId, request.Mobile.Trim(), request.Otp, ct))
            throw new UnauthorizedAccessException();
        await using var tenantDb = new BerynxDbContext(dbOptions, new PublicTenantScope(link.TenantId));
        var quote = await tenantDb.Set<M05Quotation>()
            .SingleOrDefaultAsync(x => x.QuotationId == link.QuotationId, ct);
        if (quote?.Status == request.Decision)
            return ApplicationResult.Ok(new { quote.Number, quote.Status, duplicate = true });
        if (quote is null || quote.Status != "Sent" ||
            quote.ValidUntil < DateOnly.FromDateTime(DateTime.UtcNow))
            return ApplicationResult.Conflict(new { detail = "This quotation is no longer open for a customer decision." });
        if (request.Decision is not ("Accepted" or "Rejected"))
            throw new ValidationException("Choose Accepted or Rejected.");
        if (request.Decision == "Rejected" && string.IsNullOrWhiteSpace(request.RejectionReason))
            throw new ValidationException("A rejection reason is required.");
        var now = DateTimeOffset.UtcNow;
        quote.Status = request.Decision;
        quote.AcceptedAt = request.Decision == "Accepted" ? now : null;
        quote.RejectedAt = request.Decision == "Rejected" ? now : null;
        quote.Version++;
        quote.UpdatedAt = now;
        tenantDb.Add(new M05QuotationActivity
        {
            TenantId = quote.TenantId,
            ActivityId = Guid.NewGuid(),
            QuotationId = quote.QuotationId,
            Action = request.Decision,
            DetailJson = JsonSerializer.Serialize(new
            {
                mobile = request.Mobile.Trim(),
                reason = request.RejectionReason?.Trim(),
                verifiedByOtp = true
            }, Json),
            At = now
        });
        if (quote.SourceEnquiryId is { } enquiryId)
        {
            var enquiry = await tenantDb.Set<M04Enquiry>()
                .SingleOrDefaultAsync(x => x.EnquiryId == enquiryId, ct);
            if (enquiry is not null && request.Decision == "Accepted" && enquiry.Status == "Quotation Sent")
            {
                enquiry.Status = "Negotiation";
                enquiry.Version++;
                enquiry.UpdatedAt = now;
            }
            tenantDb.Add(new M04EnquiryActivity
            {
                TenantId = quote.TenantId,
                ActivityId = Guid.NewGuid(),
                EnquiryId = enquiryId,
                ActorUserId = null,
                Kind = $"Quotation{request.Decision}",
                Outcome = quote.Number ?? "",
                Notes = request.RejectionReason?.Trim() ?? "",
                At = now
            });
        }
        tenantDb.Add(new M02AuditEvent
        {
            TenantId = quote.TenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = null,
            ActorSubject = "VerifiedCustomerOTP",
            Action = $"Customer {request.Decision} quotation",
            EntityType = "M05Quotation",
            EntityId = quote.QuotationId,
            Before = "{}",
            After = JsonSerializer.Serialize(new
            {
                quote.Number,
                request.Decision,
                mobile = request.Mobile.Trim(),
                reason = request.RejectionReason?.Trim(),
                verifiedAt = now
            }, Json),
            At = now
        });
        await tenantDb.SaveChangesAsync(ct);
        return ApplicationResult.Ok(new { quote.Number, quote.Status, recordedAt = now });
    }

    private async Task<M05QuotationLink?> PublicLink(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 128) return null;
        return await db.Set<M05QuotationLink>().IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(
            x => x.TokenHash == QuotationPolicy.HashToken(token) && x.RevokedAt == null && x.ExpiresAt > DateTimeOffset.UtcNow, ct);
    }

    private async Task<BuiltQuote> Build(Guid tenantId, QuoteWrite request, CancellationToken ct)
    {
        QuotationPolicy.ValidateHeaderAndLines(
            request.CustomerPartyId, request.PriceBasis, request.ValidUntil,
            request.DeliveryTerms, request.TermsAndConditions, request.InternalNotes,
            request.Lines?.Length ?? 0, request.Charges?.Length ?? int.MaxValue,
            (request.Lines ?? []).Select(l => (l.Quantity, l.DiscountPercent, l.UnitCode)));
        var customer = await db.Set<M03Party>().AsNoTracking().SingleOrDefaultAsync(
            x => x.PartyId == request.CustomerPartyId && x.IsActive, ct)
            ?? throw new ValidationException("Choose an active M03 customer.");
        if (!await db.Set<M03PartyRole>().AnyAsync(x => x.PartyId == customer.PartyId && x.RoleCode == "Customer", ct))
            throw new ValidationException("The selected M03 party does not have the Customer role.");
        var site = request.SiteId is { } siteId
            ? await db.Set<M03Site>().AsNoTracking().SingleOrDefaultAsync(
                x => x.SiteId == siteId && x.CustomerPartyId == customer.PartyId && x.Status == "Active", ct)
              ?? throw new ValidationException("Choose an active site belonging to the selected customer.")
            : null;
        var contact = request.ContactId is { } contactId
            ? await db.Set<M03Contact>().AsNoTracking().SingleOrDefaultAsync(
                x => x.ContactId == contactId && x.PartyId == customer.PartyId && x.IsActive, ct)
              ?? throw new ValidationException("Choose an active contact belonging to the selected customer.")
            : null;
        if (request.PaymentTermId is { } termId &&
            !await db.Set<M03PaymentTerm>().AnyAsync(x => x.PaymentTermId == termId && x.IsActive, ct))
            throw new ValidationException("Choose an active M03 payment term.");
        if (site?.BranchId is { } siteBranch && request.BranchId is { } requestedBranch && siteBranch != requestedBranch)
            throw new ValidationException("The selected site belongs to a different branch.");
        var branchId = site?.BranchId ?? request.BranchId;
        var setupTenant = await db.Set<Tenant>().AsNoTracking().SingleAsync(x => x.TenantId == tenantId, ct);
        var setup = OnboardingStore.Decode(setupTenant);
        var branch = branchId is { } branchKey ? setup.Branches.SingleOrDefault(x => x.Id == branchKey) : null;
        if (branchId is not null && branch is null)
            throw new ValidationException("Choose a branch configured for this tenant.");
        var sellerGstin = branch?.Gstin ?? setup.Registrations.FirstOrDefault() ?? "";
        var place = request.PlaceOfSupplyStateCode.Trim();
        if (place.Length != 2 || !place.All(char.IsDigit))
            throw new ValidationException("Place of supply must be a two-digit GST state code.");
        var effectiveOn = DateOnly.FromDateTime(DateTime.UtcNow);
        var lines = new List<BuiltLine>();
        foreach (var input in request.Lines!)
        {
            var product = await db.Set<M03Product>().AsNoTracking().SingleOrDefaultAsync(
                x => x.ProductId == input.ProductId && x.IsActive, ct)
                ?? throw new ValidationException("Choose an active M03 product.");
            if (!string.Equals(product.BaseUnitCode, input.UnitCode.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new ValidationException("Quotation UOM must match the product's configured base unit.");
            if (product.Category == "RMC" && string.IsNullOrWhiteSpace(input.RmcGrade))
                throw new ValidationException("RMC quotations require an approved grade rate-card selection.");
            if (product.Category != "RMC" && (input.RmcGrade is not null || input.RmcSlumpBand is not null ||
                input.RmcAdmixtureCode is not null || input.RmcPumpType is not null))
                throw new ValidationException("RMC rate-card fields are valid only for RMC products.");
            decimal listRate;
            Guid? priceListId = null;
            string rateSource;
            if (!string.IsNullOrWhiteSpace(input.RmcGrade))
            {
                if (string.IsNullOrWhiteSpace(input.RmcSlumpBand) ||
                    string.IsNullOrWhiteSpace(input.RmcAdmixtureCode) ||
                    string.IsNullOrWhiteSpace(input.RmcPumpType))
                    throw new ValidationException("RMC grade, slump band, admixture and pump type are required together.");
                var rmc = await masters.ResolveRmc(input.ProductId, input.RmcGrade,
                    input.RmcSlumpBand, input.RmcAdmixtureCode, input.RmcPumpType,
                    effectiveOn, ct, request.PriceBasis);
                listRate = rmc.Rate;
                rateSource = "ApprovedRmcRateCard";
            }
            else
            {
                var price = await masters.ResolvePrice(customer.PartyId, input.ProductId, effectiveOn,
                    ct, input.Rate, request.PriceBasis);
                listRate = price.Rate;
                priceListId = price.PriceListId;
                rateSource = price.Precedence;
            }
            var rate = input.Rate ?? listRate;
            if (input.Rate is not null && rate != listRate)
                rateSource = "ManualOverride";
            if (rate < 0 || decimal.Round(rate, 4) != rate)
                throw new ValidationException("Rates must be non-negative with up to four decimals.");
            var taxRate = await masters.ResolveTaxRate(input.ProductId, customer.CustomerCategory,
                effectiveOn, sellerGstin, customer.Gstin, place, ct);
            var intraState = sellerGstin.Length >= 2 && sellerGstin[..2] == place;
            var amounts = M05QuotationCalculator.CalculateLine(input.Quantity, rate,
                input.DiscountPercent, taxRate.RatePercent, intraState);
            var taxSnapshot = M03TaxSnapshot.Create(
                input.ProductId, taxRate.HsnCode, taxRate.SellerGstin, taxRate.BuyerGstin,
                taxRate.PlaceOfSupplyStateCode ?? place, effectiveOn, taxRate.Source,
                amounts.TaxableAmount, taxRate.RatePercent,
                intraState ? taxRate.RatePercent / 2m : 0m,
                intraState ? taxRate.RatePercent / 2m : 0m,
                intraState ? 0m : taxRate.RatePercent, taxRate.SourceRateId);
            lines.Add(new BuiltLine(new M05QuotationLine
            {
                TenantId = tenantId,
                LineId = Guid.NewGuid(),
                ProductId = product.ProductId,
                Description = product.Name,
                Quantity = input.Quantity,
                UnitCode = product.BaseUnitCode,
                Rate = rate,
                DiscountPercent = input.DiscountPercent,
                GstPercent = taxRate.RatePercent,
                TaxableAmount = amounts.TaxableAmount,
                CgstAmount = amounts.CgstAmount,
                SgstAmount = amounts.SgstAmount,
                IgstAmount = amounts.IgstAmount,
                TaxAmount = amounts.TaxAmount,
                Total = amounts.Total,
                PriceListId = priceListId,
                RateSource = rateSource,
                RmcGrade = input.RmcGrade,
                RmcSlumpBand = input.RmcSlumpBand,
                RmcAdmixtureCode = input.RmcAdmixtureCode,
                RmcPumpType = input.RmcPumpType,
                TaxSnapshotJson = JsonSerializer.Serialize(taxSnapshot, Json)
            }, false, input.DiscountPercent));
            if (!string.IsNullOrWhiteSpace(input.RmcGrade))
            {
                var rmcRate = await db.Set<M03RmcRateCard>().AsNoTracking().SingleAsync(x =>
                    x.ProductId == input.ProductId && x.Grade == input.RmcGrade &&
                    x.SlumpBand == input.RmcSlumpBand && x.AdmixtureCode == input.RmcAdmixtureCode &&
                    x.PumpType == input.RmcPumpType && x.PriceBasis == request.PriceBasis &&
                    x.IsActive && x.IsApproved &&
                    x.EffectiveFrom <= effectiveOn && (x.EffectiveTo == null || x.EffectiveTo >= effectiveOn), ct);
                lines[^1] = lines[^1] with { BelowMinimum = input.Rate is not null && input.Rate < rmcRate.Rate };
            }
            else
            {
                var priceCheck = await masters.ResolvePrice(customer.PartyId, input.ProductId,
                    effectiveOn, ct, rate, request.PriceBasis);
                lines[^1] = lines[^1] with { BelowMinimum = priceCheck.ProposedRateBelowMinimum };
            }
        }

        var charges = new List<M05QuotationCharge>();
        foreach (var input in request.Charges!)
        {
            if (input.Amount < 0 || decimal.Round(input.Amount, 2) != input.Amount ||
                string.IsNullOrWhiteSpace(input.Description) || input.Description.Length > 200)
                throw new ValidationException("Charges require a description and non-negative two-decimal amount.");
            var type = input.ChargeTypeId is { } chargeTypeId
                ? await db.Set<M03ChargeType>().AsNoTracking().SingleOrDefaultAsync(
                    x => x.ChargeTypeId == chargeTypeId && x.IsActive, ct)
                  ?? throw new ValidationException("Choose an active M03 charge type.")
                : null;
            var taxRate = type?.DefaultTaxRatePercent ?? 0m;
            var intraState = sellerGstin.Length >= 2 && sellerGstin[..2] == place;
            var amounts = M05QuotationCalculator.CalculateLine(1m, input.Amount, 0m, taxRate, intraState);
            charges.Add(new M05QuotationCharge
            {
                TenantId = tenantId,
                ChargeId = Guid.NewGuid(),
                ChargeTypeId = type?.ChargeTypeId,
                Description = input.Description.Trim(),
                Amount = input.Amount,
                TaxRatePercent = taxRate,
                CgstAmount = amounts.CgstAmount,
                SgstAmount = amounts.SgstAmount,
                IgstAmount = amounts.IgstAmount,
                TaxAmount = amounts.TaxAmount,
                Total = amounts.Total,
                TaxTreatmentSnapshotJson = JsonSerializer.Serialize(new
                {
                    source = "M03ChargeType.DefaultTaxRatePercent",
                    hsnCode = type?.HsnCode,
                    effectiveOn,
                    placeOfSupply = place,
                    sellerGstin
                }, Json)
            });
        }
        if (branchId is { } costBranch)
        {
            var asOf = DateTimeOffset.UtcNow;
            var rates = PurchaseCostEvidence.RecentRates(db, costBranch, asOf);
            foreach (var line in lines.Select(x => x.Line))
            {
                var rateEvidence = await rates.FirstOrDefaultAsync(x => x.ProductId == line.ProductId &&
                    x.Unit == line.UnitCode, ct);
                if (rateEvidence is not null)
                    line.MaterialCostEstimateJson = JsonSerializer.Serialize(rateEvidence, PurchaseCostEvidence.Json);
            }
        }
        var subtotal = lines.Sum(x => x.Line.GrossAmount());
        var discountTotal = lines.Sum(x => x.Line.DiscountAmount());
        var chargesTotal = charges.Sum(x => x.Amount);
        var taxTotal = lines.Sum(x => x.Line.TaxAmount) + charges.Sum(x => x.TaxAmount);
        var total = lines.Sum(x => x.Line.Total) + chargesTotal + charges.Sum(x => x.TaxAmount);
        var rateComparisons = lines.Select(x => new
        {
            productId = x.Line.ProductId,
            x.Line.Rate,
            x.Line.RateSource,
            belowMinimum = x.BelowMinimum,
            costStatus = "Unavailable"
        }).ToArray();
        return new(customer, site, contact, branchId, place, sellerGstin,
            setup.Company?.LegalName ?? setupTenant.Name, lines, charges, subtotal,
            discountTotal, chargesTotal, taxTotal, total, lines.Any(x => x.BelowMinimum), rateComparisons);
    }

    private static M05Quotation NewQuotation(
        QuoteWrite request, BuiltQuote built, Guid tenantId, Guid actorUserId, DateTimeOffset now)
    {
        var contact = built.Contact;
        var siteAddress = built.Site is null ? "" :
            string.Join(", ", new[] { built.Site.Address, built.Site.City, built.Site.StateCode }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return new M05Quotation
        {
            TenantId = tenantId,
            QuotationId = Guid.NewGuid(),
            SeriesId = Guid.NewGuid(),
            SourceEnquiryId = null,
            CustomerPartyId = built.Customer.PartyId,
            SiteId = built.Site?.SiteId,
            ContactId = contact?.ContactId,
            BranchId = built.BranchId,
            SalespersonUserId = actorUserId,
            Status = "Draft",
            PriceBasis = request.PriceBasis,
            ValidUntil = request.ValidUntil,
            PaymentTermId = request.PaymentTermId,
            PlaceOfSupplyStateCode = built.PlaceOfSupply,
            CompanyLegalNameSnapshot = built.CompanyName,
            SellerGstinSnapshot = built.SellerGstin,
            CustomerNameSnapshot = built.Customer.TradeName ?? built.Customer.LegalName,
            CustomerGstinSnapshot = built.Customer.Gstin,
            CustomerAddressSnapshot = built.Customer.BillingAddress ?? "",
            SiteAddressSnapshot = siteAddress,
            DeliveryTerms = request.DeliveryTerms.Trim(),
            TermsAndConditions = request.TermsAndConditions.Trim(),
            InternalNotes = request.InternalNotes.Trim(),
            Subtotal = built.Subtotal,
            DiscountTotal = built.DiscountTotal,
            ChargesTotal = built.ChargesTotal,
            TaxTotal = built.TaxTotal,
            Total = built.Total,
            CostStatus = "Unavailable",
            CreditStatus = built.Customer.CreditStatus,
            CreditSnapshotJson = JsonSerializer.Serialize(new
            {
                built.Customer.CreditStatus,
                built.Customer.CreditLimit,
                built.Customer.CreditDays,
                creditPolicy = built.Customer.CreditPolicy
            }, Json),
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private static void ApplyQuote(M05Quotation quote, QuoteWrite request, BuiltQuote built)
    {
        quote.CustomerPartyId = built.Customer.PartyId;
        quote.SiteId = built.Site?.SiteId;
        quote.ContactId = built.Contact?.ContactId;
        quote.BranchId = built.BranchId;
        quote.PriceBasis = request.PriceBasis;
        quote.ValidUntil = request.ValidUntil;
        quote.PaymentTermId = request.PaymentTermId;
        quote.PlaceOfSupplyStateCode = built.PlaceOfSupply;
        quote.CompanyLegalNameSnapshot = built.CompanyName;
        quote.SellerGstinSnapshot = built.SellerGstin;
        quote.CustomerNameSnapshot = built.Customer.TradeName ?? built.Customer.LegalName;
        quote.CustomerGstinSnapshot = built.Customer.Gstin;
        quote.CustomerAddressSnapshot = built.Customer.BillingAddress ?? "";
        quote.SiteAddressSnapshot = built.Site is null ? "" :
            string.Join(", ", new[] { built.Site.Address, built.Site.City, built.Site.StateCode }.Where(x => !string.IsNullOrWhiteSpace(x)));
        quote.DeliveryTerms = request.DeliveryTerms.Trim();
        quote.TermsAndConditions = request.TermsAndConditions.Trim();
        quote.InternalNotes = request.InternalNotes.Trim();
        quote.Subtotal = built.Subtotal;
        quote.DiscountTotal = built.DiscountTotal;
        quote.ChargesTotal = built.ChargesTotal;
        quote.TaxTotal = built.TaxTotal;
        quote.Total = built.Total;
    }

    private static M05QuotationLine CopyLine(M05QuotationLine source, M05Quotation quote)
    {
        source.TenantId = quote.TenantId;
        source.LineId = Guid.NewGuid();
        source.QuotationId = quote.QuotationId;
        return source;
    }

    private static M05QuotationCharge CopyCharge(M05QuotationCharge source, M05Quotation quote)
    {
        source.TenantId = quote.TenantId;
        source.ChargeId = Guid.NewGuid();
        source.QuotationId = quote.QuotationId;
        return source;
    }

    private async Task<Guid?> SubmitApprovalIfRequired(
        M05Quotation quote, BuiltQuote built, M02User actor, CancellationToken ct)
    {
        if (!built.BelowMinimum && built.Lines.All(x => x.DiscountPercent == 0m))
            return null;
        var snapshot = JsonSerializer.SerializeToElement(new
        {
            quote.QuotationId, quote.Total, quote.DiscountTotal, quote.PriceBasis,
            lines = built.Lines.Select(x => new
            {
                x.Line.ProductId, x.Line.Quantity, x.Line.UnitCode, x.Line.Rate,
                x.Line.DiscountPercent, x.Line.GstPercent, x.Line.Total, x.BelowMinimum
            }),
            costStatus = "Unavailable",
            belowMinimumRate = built.BelowMinimum
        }, Json);
        var discount = built.Lines.Count == 0 ? 0m : built.Lines.Max(x => x.DiscountPercent);
        var requestId = await approvals.Submit(new ApprovalSubmission(
            "M05Quotation", quote.QuotationId, quote.BranchId, null, actor.UserId,
            quote.Total, discount, null, built.Customer.CreditStatus, snapshot), ct);
        if (built.BelowMinimum && requestId is null)
            throw new ValidationException("A rate is below the M03 minimum. Configure a matching M02 quotation approval rule before saving it.");
        return requestId;
    }

    private Task<bool> CanView(Guid userId, M05Quotation quote, CancellationToken ct) =>
        access.CanAccess("M05", userId, "m05.quotations.view",
            quote.BranchId, null, quote.SalespersonUserId, ct, write: false);

    private Task<bool> CanWrite(Guid userId, string permission, Guid? branchId, Guid? ownerId, CancellationToken ct) =>
        access.CanAccess("M05", userId, permission, branchId, null, ownerId, ct, write: true);

    private void AddActivity(M05Quotation quote, Guid? actorUserId, string action, object detail) =>
        db.Add(new M05QuotationActivity
        {
            TenantId = quote.TenantId,
            ActivityId = Guid.NewGuid(),
            QuotationId = quote.QuotationId,
            ActorUserId = actorUserId,
            Action = action,
            DetailJson = JsonSerializer.Serialize(detail, Json),
            At = DateTimeOffset.UtcNow
        });

    private void AddAudit(M05Quotation quote, M02User actor, string action, object after) =>
        AddAudit(quote.TenantId, actor, action, "M05Quotation", quote.QuotationId, null, after);

    private void AddAudit(
        Guid tenantId, M02User actor, string action, string entityType, Guid? entityId, object? before, object? after) =>
        db.Add(new M02AuditEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actor.UserId,
            ActorSubject = actor.ProviderSubject ?? actor.UserId.ToString(),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Before = JsonSerializer.Serialize(before ?? new { }, Json),
            After = JsonSerializer.Serialize(after ?? new { }, Json),
            At = DateTimeOffset.UtcNow
        });
}
