namespace Berynx.Application.Quotations;

public interface IM05CustomerOtpProvider
{
    bool IsConfigured { get; }
    Task<bool> Send(Guid tenantId, Guid quotationId, string mobile, CancellationToken cancellationToken);
    Task<bool> Verify(Guid tenantId, Guid quotationId, string mobile, string code, CancellationToken cancellationToken);
}
