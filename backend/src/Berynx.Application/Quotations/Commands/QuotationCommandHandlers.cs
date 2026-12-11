using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Quotations.Commands;

public sealed record CreateQuotationCommand(QuoteWrite Request);
public sealed record CreateQuotationFromEnquiryCommand(Guid EnquiryId, QuoteFromEnquiryWrite Request);
public sealed record UpdateQuotationDraftCommand(Guid QuotationId, QuoteWrite Request);
public sealed record ReviseQuotationCommand(Guid QuotationId, QuoteWrite Request);
public sealed record CloneQuotationCommand(Guid QuotationId, QuoteWrite Request);
public sealed record IssueQuotationCommand(Guid QuotationId);
public sealed record CancelQuotationCommand(Guid QuotationId);
public sealed record SendPublicQuotationOtpCommand(string Token, PublicOtpRequest Request);
public sealed record RecordPublicQuotationDecisionCommand(string Token, PublicDecisionRequest Request);

public sealed class QuotationCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IQuotationsWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(CreateQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.create", ct);
        if (string.IsNullOrWhiteSpace(command.Request.IdempotencyKey))
            throw new ValidationException("An idempotency key is required.");
        return await writeStore.CreateQuotation(tenant.TenantId, actor, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CreateQuotationFromEnquiryCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.create", ct);
        await access.Require("M04", "m04.enquiries.view", ct);
        if (string.IsNullOrWhiteSpace(command.Request.IdempotencyKey))
            throw new ValidationException("An idempotency key is required.");
        return await writeStore.CreateFromEnquiry(tenant.TenantId, actor, command.EnquiryId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(UpdateQuotationDraftCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.edit", ct);
        return await writeStore.UpdateDraft(tenant.TenantId, actor, command.QuotationId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(ReviseQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.edit", ct);
        return await writeStore.Revise(tenant.TenantId, actor, command.QuotationId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(CloneQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.create", ct);
        return await writeStore.Clone(tenant.TenantId, actor, command.QuotationId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(IssueQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.issue", ct);
        return await writeStore.Issue(tenant.TenantId, actor, command.QuotationId, ct);
    }

    public async Task<ApplicationResult> Handle(CancelQuotationCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M05", "m05.quotations.cancel", ct);
        return await writeStore.Cancel(actor, command.QuotationId, ct);
    }

    public Task<ApplicationResult> Handle(SendPublicQuotationOtpCommand command, CancellationToken ct) =>
        writeStore.SendPublicOtp(command.Token, command.Request, ct);

    public Task<ApplicationResult> Handle(RecordPublicQuotationDecisionCommand command, CancellationToken ct) =>
        writeStore.RecordPublicDecision(command.Token, command.Request, ct);
}
