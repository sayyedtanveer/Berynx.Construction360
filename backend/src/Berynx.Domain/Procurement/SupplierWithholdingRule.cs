namespace Berynx.Domain.Procurement;

public sealed record SupplierWithholdingRule(string Category, DateOnly EffectiveFrom, DateOnly? EffectiveTo,
    string Basis, decimal Threshold, decimal RatePercent, string AuthorizationReference);
