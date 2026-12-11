using Berynx.Application.Common;
using Berynx.Application.Tenancy;

namespace Berynx.Application.Invoicing.Queries.GetInvoicingSettings;

public sealed record GetInvoicingSettingsQuery;

public sealed class GetInvoicingSettingsHandler(
    ITenantModuleAccess access,
    IInvoiceReadStore readStore)
{
    public async Task<ApplicationResult> HandleAsync(GetInvoicingSettingsQuery _, CancellationToken ct)
    {
        await access.Require("M10", "m10.invoices.view", ct);
        var payload = await readStore.GetSettingsAsync(ct);
        return ApplicationResult.Ok(payload);
    }
}
