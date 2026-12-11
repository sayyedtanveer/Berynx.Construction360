using Berynx.Api.Common;
using Berynx.Application.Expenses;
using Berynx.Application.Expenses.Commands;
using Berynx.Application.Expenses.Queries;

namespace Berynx.Api.Expenses;

public static class ExpenseEndpoints
{
    public static void MapExpenseEndpoints(this RouteGroupBuilder api)
    {
        api.MapGet("/categories", async (ExpenseQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListExpenseCategoriesQuery(), ct)));

        api.MapPost("/categories", async (M14CategoryRequest request,
            ExpenseCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateExpenseCategoryCommand(request), ct)).ToHttpResult());

        api.MapGet("/expenses", async (ExpenseQueryHandlers handlers, CancellationToken ct) =>
            Results.Ok(await handlers.Handle(new ListExpensesQuery(), ct)));

        api.MapPost("/expenses", async (M14CreateExpenseRequest request,
            ExpenseCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new CreateExpenseCommand(request), ct)).ToHttpResult());

        api.MapPost("/expenses/{expenseId:guid}/sync-approval", async (Guid expenseId,
            ExpenseCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new SyncExpenseApprovalCommand(expenseId), ct)).ToHttpResult());

        api.MapPost("/expenses/{expenseId:guid}/post", async (Guid expenseId,
            ExpenseCommandHandlers handlers, CancellationToken ct) =>
            (await handlers.Handle(new PostExpenseCommand(expenseId), ct)).ToHttpResult());
    }
}
