namespace Berynx.Application.Expenses;

public interface IExpensesReadStore
{
    Task<IReadOnlyList<object>> ListCategoriesAsync(CancellationToken ct);

    Task<IReadOnlyList<object>> ListExpensesAsync(
        IReadOnlyList<(string ScopeType, Guid? ScopeId)> scopes,
        CancellationToken ct);
}
