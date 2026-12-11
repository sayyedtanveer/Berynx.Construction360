using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using System.ComponentModel.DataAnnotations;

namespace Berynx.Application.Invoicing.Commands.UpdateInvoicingSettings;

public sealed record UpdateInvoicingSettingsCommand(M10UpdateSettingsRequest Request);

public sealed class UpdateInvoicingSettingsHandler(
    ITenantModuleAccess access,
    IInvoiceWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(UpdateInvoicingSettingsCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M10", "m10.invoices.post", ct);
        var scopes = await access.Scopes(actor.UserId, "m10.invoices.post", ct);
        if (!scopes.Any(x => x.ScopeType == "All"))
            return ApplicationResult.Forbid();

        var r = command.Request;
        if (r.TcsAnnualThreshold < 0 || r.TcsRatePercent < 0 || r.TcsRatePercent > 10 ||
            r.EInvoiceCancellationWindowHours < 1 || r.EInvoiceCancellationWindowHours > 168)
            throw new ValidationException("Enter valid non-negative TCS settings and an IRN cancellation window between 1 and 168 hours.");
        if (r.TcsEnabled && (r.TcsAnnualThreshold <= 0 || r.TcsRatePercent <= 0))
            throw new ValidationException("Positive TCS annual threshold and rate percent are required when TCS is enabled.");

        return await store.UpdateSettingsAsync(actor.UserId, r, ct);
    }
}
