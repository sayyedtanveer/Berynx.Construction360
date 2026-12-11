using Berynx.Domain.Delivery.Policies;

namespace Berynx.Domain.Delivery;

public static class M08Rules
{
    public static bool CanTransitionTrip(string from, string to) =>
        DeliveryTransitionPolicy.CanTransitionTrip(from, to);

    public static void RequireTripTransition(string from, string to) =>
        DeliveryTransitionPolicy.RequireTripTransition(from, to);

    public static bool CanTransitionPour(string from, string to) =>
        DeliveryTransitionPolicy.CanTransitionPour(from, to);

    public static void RequirePourTransition(string from, string to) =>
        DeliveryTransitionPolicy.RequirePourTransition(from, to);

    public static IReadOnlyList<decimal> SuggestTripLoads(decimal quantity, decimal vehicleCapacity) =>
        TripPlanningPolicy.SuggestTripLoads(quantity, vehicleCapacity);

    public static void ValidateAssignment(
        DateTimeOffset tripStart, DateTimeOffset tripEnd,
        IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> existingAssignments) =>
        TripPlanningPolicy.ValidateAssignment(tripStart, tripEnd, existingAssignments);

    public static void ValidateDeliveredQuantity(
        decimal ordered, decimal alreadyDelivered, decimal tripDelivered, decimal tolerancePercent) =>
        TripPlanningPolicy.ValidateDeliveredQuantity(ordered, alreadyDelivered, tripDelivered, tolerancePercent);

    public static void ValidateTimestampSequence(M08Trip trip, string target, DateTimeOffset at) =>
        DeliveryTransitionPolicy.ValidateTimestampSequence(trip, target, at);

    public static decimal PartLoadCharge(decimal loadQuantity, decimal minimumQuantity, decimal rate) =>
        TripChargePolicy.PartLoadCharge(loadQuantity, minimumQuantity, rate);

    public static decimal WaitingCharge(
        decimal waitingMinutes, decimal freeMinutes, decimal rate, string rateUnit) =>
        TripChargePolicy.WaitingCharge(waitingMinutes, freeMinutes, rate, rateUnit);

    public static bool CanReviewReceiverEvidence(M08Trip trip) =>
        ReceiverEvidencePolicy.CanReviewReceiverEvidence(trip);

    public static bool IsReceiverVerified(M08Trip trip) =>
        ReceiverEvidencePolicy.IsReceiverVerified(trip);

    public static bool HasSubmittedEvidenceReference(M08Trip trip) =>
        ReceiverEvidencePolicy.HasSubmittedEvidenceReference(trip);
}
