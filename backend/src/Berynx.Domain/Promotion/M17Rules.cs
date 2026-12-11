using Berynx.Domain.Promotion.Policies;

namespace Berynx.Domain.Promotion;

public static class M17Rules
{
    public static bool CanSendPromotionalMessage(bool optedIn, DateTimeOffset? optedOutAt) =>
        PromotionPolicy.CanSendPromotionalMessage(optedIn, optedOutAt);

    public static string RequireChannel(string channel) =>
        PromotionPolicy.RequireChannel(channel);
}
