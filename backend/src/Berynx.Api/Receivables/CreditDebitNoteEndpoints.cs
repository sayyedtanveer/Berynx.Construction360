using Berynx.Api.Common;
using Berynx.Application.Receivables;
using Berynx.Application.Receivables.Commands.Notes;
using Berynx.Application.Receivables.Queries;

namespace Berynx.Api.Receivables;

public static class CreditDebitNoteEndpoints
{
    public static RouteGroupBuilder MapCreditDebitNoteRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/notes", async (
            string? noteType, Guid? customerId, string? status, ListNotesHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new ListNotesQuery(noteType, customerId, status), ct)).ToHttpResult());

        api.MapGet("/notes/{noteId:guid}", async (
            Guid noteId, GetNoteRecordHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new GetNoteRecordQuery(noteId), ct)).ToHttpResult());

        api.MapPost("/notes/drafts", async (
            M11NoteDraftRequest request, CreateNoteDraftHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CreateNoteDraftCommand(request), ct)).ToHttpResult());

        api.MapPost("/notes/{noteId:guid}/post", async (
            Guid noteId, M11NoteActionRequest request, PostNoteHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new PostNoteCommand(noteId, request), ct)).ToHttpResult());

        api.MapPost("/notes/{noteId:guid}/cancel", async (
            Guid noteId, M11NoteActionRequest request, CancelNoteHandler handler, CancellationToken ct) =>
            (await handler.HandleAsync(new CancelNoteCommand(noteId, request), ct)).ToHttpResult());

        return api;
    }
}
