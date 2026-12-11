using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Accounting;

namespace Berynx.Application.Accounting.Commands.Periods;

public sealed record LockPeriodCommand(M12FinancialPeriod Request);
public sealed record UnlockPeriodCommand(M12UnlockPeriodRequest Request);
public sealed record YearEndCloseCommand(M12YearEndCloseRequest Request);

public sealed class LockPeriodHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(LockPeriodCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.periods.manage", ct);
        var r = command.Request;
        if (!r.IsLocked || r.PeriodStart.Day != 1 ||
            r.PeriodEnd != r.PeriodStart.AddMonths(1).AddDays(-1) ||
            string.IsNullOrWhiteSpace(r.LockReason))
            throw new ValidationException("Lock a complete calendar month with a reason.");
        return await store.LockPeriodAsync(actor.UserId, tenant.TenantId, r, ct);
    }
}

public sealed class UnlockPeriodHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(UnlockPeriodCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.periods.manage", ct);
        if (string.IsNullOrWhiteSpace(command.Request.Reason) || command.Request.Reason.Trim().Length > 1000)
            throw new ValidationException("An unlock reason of 1–1000 characters is required.");
        return await store.UnlockPeriodAsync(actor.UserId, tenant.TenantId, command.Request, ct);
    }
}

public sealed class YearEndCloseHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IAccountingWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(YearEndCloseCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.periods.manage", ct);
        if (command.Request.FiscalYear < 2000 || command.Request.FiscalYear > 2100)
            throw new ValidationException("Enter a valid 4-digit fiscal year.");
        if (string.IsNullOrWhiteSpace(command.Request.RetainedEarningsLedgerCode))
            throw new ValidationException("Specify the Retained Earnings account code.");
        return await store.YearEndCloseAsync(actor.UserId, tenant.TenantId, command.Request, ct);
    }
}
