using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Gst.Commands;

public sealed record ReviewGstExceptionCommand(M13ExceptionReviewRequest Request);
public sealed record MarkGstPeriodFiledCommand(M13MarkFiledRequest Request);

public sealed class GstCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IGstWriteStore writeStore)
{
    public async Task<ApplicationResult> Handle(ReviewGstExceptionCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M13", "m13.exceptions.review", ct);
        if (string.IsNullOrWhiteSpace(command.Request.ExceptionCode) ||
            string.IsNullOrWhiteSpace(command.Request.ReviewNote))
            throw new ValidationException("Exception code and review note are required.");
        return await writeStore.ReviewException(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(MarkGstPeriodFiledCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M13", "m13.periods.file", ct);
        return await writeStore.MarkFiled(tenant.TenantId, actor.UserId, command.Request, ct);
    }
}
