using Berynx.Application.Tenancy;

namespace Berynx.Application.Expenses.Queries;

public sealed record ListExpenseCategoriesQuery;
public sealed record ListExpensesQuery;

public sealed class ExpenseQueryHandlers(ITenantModuleAccess access, IExpensesReadStore readStore)
{
    public async Task<IReadOnlyList<object>> Handle(ListExpenseCategoriesQuery _, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M14", "m14.expenses.view", ct);
        return await readStore.ListCategoriesAsync(ct);
    }

    public async Task<IReadOnlyList<object>> Handle(ListExpensesQuery _, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M14", "m14.expenses.view", ct);
        var scopes = await access.Scopes(actor.UserId, "m14.expenses.view", ct);
        return await readStore.ListExpensesAsync(scopes, ct);
    }
}
