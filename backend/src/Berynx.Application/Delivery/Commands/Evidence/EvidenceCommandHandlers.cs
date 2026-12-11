using System.ComponentModel.DataAnnotations;
using Berynx.Application.Common;
using Berynx.Application.Tenancy;
using Berynx.Domain.Delivery;

namespace Berynx.Application.Delivery.Commands.Evidence;

public sealed record ReviewEvidenceCommand(Guid TripId, M08EvidenceReviewWrite Request);
public sealed record ResubmitEvidenceCommand(Guid TripId, M08EvidenceResubmissionWrite Request);
public sealed record UploadTripEvidenceCommand(
    Guid TripId, string Purpose, string? FileName, string? ContentType, long? ContentLength, Stream Body);
public sealed record RetryEvidenceScanCommand(Guid TripId, Guid DocumentId);

public sealed class ReviewEvidenceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IDeliveryWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ReviewEvidenceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.evidence.review", ct);
        if (command.Request.Decision is not ("Verify" or "Reject"))
            throw new ValidationException("Choose Verify or Reject.");
        var reason = command.Request.Reason?.Trim();
        if (string.IsNullOrWhiteSpace(reason) || reason.Length < 3 || reason.Length > 1000)
            throw new ValidationException("A decision reason of 3 to 1000 characters is required.");
        return await store.ReviewEvidenceAsync(actor.UserId, tenant.TenantId, command.TripId, command.Request with { Reason = reason }, ct);
    }
}

public sealed class ResubmitEvidenceHandler(
    ITenantModuleAccess access,
    ICurrentTenantContext tenant,
    IDeliveryWriteStore store)
{
    public async Task<ApplicationResult> HandleAsync(ResubmitEvidenceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.update", ct);
        var r = command.Request;
        if (string.IsNullOrWhiteSpace(r.ReceiverName) || r.ReceiverName.Trim().Length > 160 ||
            string.IsNullOrWhiteSpace(r.Reason) || r.Reason.Trim().Length < 3 ||
            r.Reason.Trim().Length > 1000)
            throw new ValidationException("Receiver name and a resubmission reason are required.");
        if (!M08SecureEvidenceReviewRules.TryParseAssetIds(r.SignatureReference, r.PhotoReference, out _))
            throw new ValidationException("Provide at least one unique secure M18 signature or photo asset ID.");
        return await store.ResubmitEvidenceAsync(actor.UserId, tenant.TenantId, command.TripId, r, ct);
    }
}

public sealed class UploadTripEvidenceHandler(ITenantModuleAccess access, IDeliveryWriteStore store)
{
    public async Task<DeliveryUploadOutcome> HandleAsync(UploadTripEvidenceCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.update", ct);
        return await store.UploadTripEvidenceAsync(
            actor.UserId, command.TripId, command.Purpose, command.FileName,
            command.ContentType, command.ContentLength, command.Body, ct);
    }
}

public sealed class RetryEvidenceScanHandler(ITenantModuleAccess access, IDeliveryWriteStore store)
{
    public async Task<DeliveryUploadOutcome> HandleAsync(RetryEvidenceScanCommand command, CancellationToken ct)
    {
        var actor = await access.CurrentUser(ct);
        await access.Require("M08", "m08.trips.update", ct);
        return await store.RetryEvidenceScanAsync(actor.UserId, command.TripId, command.DocumentId, ct);
    }
}
