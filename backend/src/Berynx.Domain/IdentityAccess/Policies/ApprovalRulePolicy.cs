using System.ComponentModel.DataAnnotations;

namespace Berynx.Domain.IdentityAccess.Policies;

public static class ApprovalRulePolicy
{
    public static bool Matches(M02ApprovalRule rule, decimal amount, decimal? discount,
        decimal? margin, string? creditStatus)
    {
        var configured = rule.AmountGreaterThan.HasValue ||
                         rule.DiscountPercentGreaterThan.HasValue ||
                         rule.MarginPercentBelow.HasValue ||
                         rule.CreditStatus is not null;
        return configured &&
               (!rule.AmountGreaterThan.HasValue || amount > rule.AmountGreaterThan.Value) &&
               (!rule.DiscountPercentGreaterThan.HasValue ||
                    discount > rule.DiscountPercentGreaterThan.Value) &&
               (!rule.MarginPercentBelow.HasValue || margin < rule.MarginPercentBelow.Value) &&
               (rule.CreditStatus is null ||
                    string.Equals(creditStatus, rule.CreditStatus, StringComparison.OrdinalIgnoreCase));
    }

    public static void ValidateDecision(Guid requester, Guid actor, string decision, string? comment)
    {
        if (requester == actor)
            throw new UnauthorizedAccessException("A requester cannot approve or reject their own request.");
        if (decision is not ("Approve" or "Reject"))
            throw new ValidationException("Choose Approve or Reject.");
        if (decision == "Reject" && string.IsNullOrWhiteSpace(comment))
            throw new ValidationException("Provide a reason when rejecting an approval.");
    }
}
