using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Accounting.Queries;

public sealed record GetAccountsQuery;
public sealed record ListVouchersQuery(Guid? BranchId, DateOnly? From, DateOnly? To, int? Page, int? PageSize);
public sealed record GetVoucherByIdQuery(Guid VoucherId);
public sealed record GetTrialBalanceQuery(DateOnly? AsOf, Guid? BranchId);
public sealed record GetLedgerBookQuery(string? LedgerCode, Guid? BranchId, DateOnly? From, DateOnly? To);
public sealed record GetFinancialStatementsQuery(DateOnly? From, DateOnly? To, Guid? BranchId);
public sealed record GetPeriodsQuery;
public sealed record GetLedgerMappingsQuery;
public sealed record GetTallyXmlExportQuery(DateOnly From, DateOnly To);

public sealed class GetAccountsHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetAccountsQuery _, CancellationToken ct)
    {
        await access.Require("M12", "m12.accounts.view", ct);
        return ApplicationResult.Ok(await readStore.GetAccountsAsync(ct));
    }
}

public sealed class ListVouchersHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(ListVouchersQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.vouchers.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.vouchers.view", ct);
        var safePage = Math.Max(1, query.Page ?? 1);
        var safeSize = Math.Clamp(query.PageSize ?? 50, 1, 200);
        return ApplicationResult.Ok(await readStore.GetVouchersAsync(query.BranchId, query.From, query.To, safePage, safeSize, scopes, ct));
    }
}

public sealed class GetVoucherByIdHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetVoucherByIdQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.vouchers.view", ct);
        var detail = await readStore.GetVoucherDetailAsync(query.VoucherId, ct);
        if (detail is null) return ApplicationResult.NotFound();
        var scopes = await access.Scopes(actor.UserId, "m12.vouchers.view", ct);
        if (!scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == detail.BranchId))
            return ApplicationResult.Forbid();
        return ApplicationResult.Ok(detail.Payload);
    }
}

public sealed class GetTrialBalanceHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetTrialBalanceQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.reports.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.reports.view", ct);
        return ApplicationResult.Ok(await readStore.GetTrialBalanceAsync(query.AsOf, query.BranchId, scopes, ct));
    }
}

public sealed class GetLedgerBookHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetLedgerBookQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.reports.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.reports.view", ct);
        return ApplicationResult.Ok(await readStore.GetLedgerBookAsync(query.LedgerCode, query.BranchId, query.From, query.To, scopes, ct));
    }
}

public sealed class GetFinancialStatementsHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetFinancialStatementsQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.reports.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.reports.view", ct);
        return ApplicationResult.Ok(await readStore.GetFinancialStatementsAsync(query.From, query.To, query.BranchId, scopes, ct));
    }
}

public sealed class GetPeriodsHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetPeriodsQuery _, CancellationToken ct)
    {
        await access.Require("M12", "m12.periods.manage", ct);
        return ApplicationResult.Ok(await readStore.GetPeriodsAsync(ct));
    }
}

public sealed class GetLedgerMappingsHandler(ITenantModuleAccess access, IAccountingReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetLedgerMappingsQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.accounts.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m12.accounts.view", ct);
        return ApplicationResult.Ok(await readStore.GetLedgerMappingsAsync(scopes, ct));
    }
}

public sealed class GetTallyXmlExportHandler(ITenantModuleAccess access, ICurrentTenantContext tenant, IAccountingReadStore readStore)
{
    public async Task<string> HandleAsync(GetTallyXmlExportQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M12", "m12.reports.view", ct);
        if (query.From == default || query.To < query.From)
            throw new System.ComponentModel.DataAnnotations.ValidationException("Choose a valid voucher export date range.");
        var scopes = await access.Scopes(actor.UserId, "m12.reports.view", ct);
        return await readStore.GetTallyXmlExportAsync(tenant.TenantId, query.From, query.To, scopes, ct);
    }
}
