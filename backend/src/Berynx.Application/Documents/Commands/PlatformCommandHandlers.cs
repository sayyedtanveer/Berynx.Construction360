using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Documents.Commands;

public sealed record ImportDataCommand(M18ImportRequest Request);
public sealed record UndoImportCommand(Guid BatchId, M18UndoImportRequest Request);

public sealed class PlatformCommandHandlers(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IM18PlatformStore store)
{
    public async Task<ApplicationResult> Handle(ImportDataCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M18", "m18.import.manage", ct);
        return await store.ImportDataAsync(tenant.TenantId, actor.UserId, command.Request, ct);
    }

    public async Task<ApplicationResult> Handle(UndoImportCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M18", "m18.import.manage", ct);
        return await store.UndoImportAsync(tenant.TenantId, actor.UserId, command.BatchId, command.Request, ct);
    }
}
