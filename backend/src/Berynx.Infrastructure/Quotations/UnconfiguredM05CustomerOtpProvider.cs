using Berynx.Application.Quotations;

namespace Berynx.Infrastructure.Quotations;

public sealed class UnconfiguredM05CustomerOtpProvider : IM05CustomerOtpProvider
{
    public bool IsConfigured => false;

    public Task<bool> Send(Guid tenantId, Guid quotationId, string mobile, CancellationToken cancellationToken) =>
        Task.FromResult(false);

    public Task<bool> Verify(Guid tenantId, Guid quotationId, string mobile, string code,
        CancellationToken cancellationToken) => Task.FromResult(false);
}
