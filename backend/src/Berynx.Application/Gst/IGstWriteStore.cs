using Berynx.Application.Common;

namespace Berynx.Application.Gst;

public interface IGstWriteStore
{
    Task<ApplicationResult> ReviewException(Guid tenantId, Guid actorUserId, M13ExceptionReviewRequest request, CancellationToken ct);
    Task<ApplicationResult> MarkFiled(Guid tenantId, Guid actorUserId, M13MarkFiledRequest request, CancellationToken ct);
}
