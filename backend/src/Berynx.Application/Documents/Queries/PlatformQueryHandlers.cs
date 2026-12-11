using Berynx.Application.Documents;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Documents.Queries;

public sealed record ListImportBatchesQuery(string? ImportType);
public sealed record GlobalSearchQuery(string Term, int Limit = 10);

public sealed class PlatformQueryHandlers(
    ITenantModuleAccess access,
    IM18PlatformStore store)
{
    public async Task<IReadOnlyList<object>> Handle(ListImportBatchesQuery query, CancellationToken ct)
    {
        await access.CurrentUser(ct);
        await access.Require("M18", "m18.import.view", ct);
        return await store.ListImportBatchesAsync(query.ImportType, ct);
    }

    public async Task<M18SearchResponse> Handle(GlobalSearchQuery query, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        var scopes = await access.Scopes(actor.UserId, "m18.documents.view", ct);
        return await store.GlobalSearchAsync(query.Term, query.Limit, scopes, ct);
    }
}
