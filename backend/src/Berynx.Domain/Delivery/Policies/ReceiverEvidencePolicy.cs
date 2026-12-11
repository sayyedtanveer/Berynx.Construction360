namespace Berynx.Domain.Delivery.Policies;

public static class ReceiverEvidencePolicy
{
    public static bool CanReviewReceiverEvidence(M08Trip trip) =>
        trip.Status == "Completed" && trip.EvidenceState == "Submitted" &&
        trip.CompletedAt is not null && !string.IsNullOrWhiteSpace(trip.ReceiverName) &&
        HasSubmittedEvidenceReference(trip) && trip.ReceiverVerifiedAt is null &&
        trip.ReceiverVerifiedByUserId is null;

    public static bool IsReceiverVerified(M08Trip trip) =>
        trip.Status == "Completed" && trip.EvidenceState == "Verified" &&
        trip.CompletedAt is not null && trip.ReceiverVerifiedAt is not null &&
        trip.ReceiverVerifiedByUserId is not null && !string.IsNullOrWhiteSpace(trip.ReceiverName) &&
        (!string.IsNullOrWhiteSpace(trip.SignatureReference) || !string.IsNullOrWhiteSpace(trip.PhotoReference));

    public static bool HasSubmittedEvidenceReference(M08Trip trip) =>
        !string.IsNullOrWhiteSpace(trip.SignatureReference) ||
        !string.IsNullOrWhiteSpace(trip.PhotoReference);
}
