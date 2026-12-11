using Berynx.Domain.DeliveryChallans.Policies;

namespace Berynx.Domain.DeliveryChallans;

public static class M09Rules
{
    public static IReadOnlyDictionary<string, string[]> Transitions => ChallanPolicy.Transitions;

    public static void RequireTransition(string from, string to) =>
        ChallanPolicy.RequireTransition(from, to);

    public static string StatusForReceiverVerification(bool receiverVerified) =>
        ChallanPolicy.StatusForReceiverVerification(receiverVerified);

    public static void ValidateCorrection(bool invoiced, decimal original, decimal revised, string? reason) =>
        ChallanPolicy.ValidateCorrection(invoiced, original, revised, reason);
}
