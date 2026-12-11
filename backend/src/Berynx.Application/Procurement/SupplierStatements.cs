using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Procurement;

public sealed record SupplierStatementOption(Guid Id, string Name);
public sealed record SupplierStatementOptions(SupplierStatementOption[] Branches, SupplierStatementOption[] Suppliers);
public sealed record SupplierStatementEntry(Guid LineId, Guid VoucherId, DateOnly Date, string Number,
    string Kind, string Reference, decimal Debit, decimal Credit);
public sealed record SupplierStatementAgeing(DateOnly AsOf, decimal Current, decimal PastDue30,
    decimal PastDue60, decimal PastDue90, decimal PastDueOver90)
{
    public decimal Total => Current + PastDue30 + PastDue60 + PastDue90 + PastDueOver90;
}

public sealed record SupplierStatement(string Branch, string Supplier, DateOnly From, DateOnly To,
    decimal Opening, decimal Debit, decimal Credit, SupplierStatementAgeing Ageing,
    int Total, int Page, int PageSize, SupplierStatementEntry[] Entries)
{
    public const int ExportLimit = 10000;
    public decimal Closing => Opening + Credit - Debit;
}

public sealed class SupplierStatementHandler(ITenantModuleAccess access, IProcurementReadStore readStore)
{
    private const string ViewPermission = "m07.purchase_orders.view";
    private const string CostPermission = "global.view_cost";

    public async Task<ApplicationResult> Options(Guid? branchId, CancellationToken ct)
    {
        var grants = await Scopes(ct);
        if (branchId.HasValue && !grants.All(scopes => CoversBranch(scopes, branchId.Value)))
            return ApplicationResult.NotFound();
        return ApplicationResult.Ok(await readStore.GetStatementOptionsAsync(branchId, grants, ct));
    }

    public async Task<ApplicationResult> Statement(Guid branchId, Guid supplierId, DateOnly from, DateOnly to,
        int page, bool export, CancellationToken ct)
    {
        var grants = await Scopes(ct);
        var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
        if (branchId == Guid.Empty || supplierId == Guid.Empty || from == default || to < from || to > today)
            return ApplicationResult.ValidationProblem(new Dictionary<string, string[]>
            {
                ["statement"] = ["Choose a branch, supplier and valid statement period through today."]
            });
        if (!grants.All(scopes => CoversBranch(scopes, branchId)))
            return ApplicationResult.NotFound();

        var statement = await readStore.GetSupplierStatementAsync(branchId, supplierId, from, to, today, page, export, ct);
        if (statement is null)
            return ApplicationResult.NotFound();
        if (export && statement.Total > SupplierStatement.ExportLimit)
            return ApplicationResult.Conflict(new { detail = "The CSV can contain up to 10,000 movements. Choose a shorter period." });

        return ApplicationResult.Ok(statement);
    }

    public static bool CoversBranch(IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes, Guid branchId) =>
        scopes.Any(x => x.ScopeType == "All" || x.ScopeType == "Branch" && x.ScopeId == branchId);

    private async Task<IReadOnlyList<IReadOnlyList<(string ScopeType, Guid? ScopeId)>>> Scopes(CancellationToken ct)
    {
        await access.Require("M07", ViewPermission, ct);
        await access.Require("M07", IM07SupplierPayments.ViewPermission, ct);
        await access.Require("M07", CostPermission, ct);
        var actor = await access.CurrentUser(ct);
        return [await access.Scopes(actor.UserId, ViewPermission, ct),
            await access.Scopes(actor.UserId, IM07SupplierPayments.ViewPermission, ct),
            await access.Scopes(actor.UserId, CostPermission, ct)];
    }
}
