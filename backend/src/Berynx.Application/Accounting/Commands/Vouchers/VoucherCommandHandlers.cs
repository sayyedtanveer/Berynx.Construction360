using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Accounting.Commands.Vouchers;

public sealed record PostManualVoucherCommand(M12PostVoucherRequest Request);
public sealed record ReverseManualVoucherCommand(Guid VoucherId, M12ReverseVoucherRequest Request);

public sealed class PostManualVoucherHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IM12PostingEngine postingEngine)
{
    public async Task<ApplicationResult> HandleAsync(PostManualVoucherCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.vouchers.post", ct);
        var r = command.Request;
        if (r.VoucherType is not ("Journal" or "Contra"))
            throw new ValidationException("Manual vouchers are limited to Journal and Contra.");
        if (string.IsNullOrWhiteSpace(r.Narration) || r.Narration.Length > 1000)
            throw new ValidationException("Voucher narration is required and cannot exceed 1,000 characters.");
        var scopes = await access.Scopes(actor.UserId, "m12.vouchers.post", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == r.BranchId))
            return ApplicationResult.Forbid();
        try
        {
            var posted = await postingEngine.PostAsync(new M12PostCommand(
                tenant.TenantId, actor.UserId, r.BranchId, r.VoucherDate,
                r.VoucherType, "Manual", null, r.IdempotencyKey,
                r.Narration.Trim(), r.Lines, IsManual: true), ct);
            return ApplicationResult.Created($"/api/v1/m12/vouchers/{posted.VoucherId}", posted);
        }
        catch (InvalidOperationException ex)
        {
            return ApplicationResult.Conflict(new { detail = ex.Message });
        }
    }
}

public sealed class ReverseManualVoucherHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ReverseManualVoucherCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.vouchers.post", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("A reversal reason of 1–1000 characters is required.");
        var scopes = await access.Scopes(actor.UserId, "m12.vouchers.post", ct);
        return await store.ReverseManualVoucherAsync(actor.UserId, tenant.TenantId, command.VoucherId, command.Request, scopes, ct);
    }
}
