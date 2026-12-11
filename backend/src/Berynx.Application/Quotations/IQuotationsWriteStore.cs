using Berynx.Application.Common;
using Berynx.Domain.IdentityAccess;

namespace Berynx.Application.Quotations;

public interface IQuotationsWriteStore
{
    Task<ApplicationResult> CreateQuotation(Guid tenantId, M02User actor, QuoteWrite request, CancellationToken ct);
    Task<ApplicationResult> CreateFromEnquiry(Guid tenantId, M02User actor, Guid enquiryId, QuoteFromEnquiryWrite request, CancellationToken ct);
    Task<ApplicationResult> UpdateDraft(Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct);
    Task<ApplicationResult> Revise(Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct);
    Task<ApplicationResult> Clone(Guid tenantId, M02User actor, Guid quotationId, QuoteWrite request, CancellationToken ct);
    Task<ApplicationResult> Issue(Guid tenantId, M02User actor, Guid quotationId, CancellationToken ct);
    Task<ApplicationResult> OpenWhatsAppShare(M02User actor, Guid quotationId, CancellationToken ct);
    Task<ApplicationResult> Cancel(M02User actor, Guid quotationId, CancellationToken ct);
    Task<ApplicationResult> SendPublicOtp(string token, PublicOtpRequest request, CancellationToken ct);
    Task<ApplicationResult> RecordPublicDecision(string token, PublicDecisionRequest request, CancellationToken ct);
}
