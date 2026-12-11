namespace Berynx.Application.Quotations;

public sealed record LineWrite(
    Guid ProductId,
    decimal Quantity,
    string UnitCode,
    decimal? Rate,
    decimal DiscountPercent,
    string? RmcGrade = null,
    string? RmcSlumpBand = null,
    string? RmcAdmixtureCode = null,
    string? RmcPumpType = null);

public sealed record ChargeWrite(Guid? ChargeTypeId, string Description, decimal Amount);

public sealed record QuoteWrite(
    Guid CustomerPartyId,
    Guid? SiteId,
    Guid? ContactId,
    Guid? BranchId,
    string PriceBasis,
    DateOnly ValidUntil,
    Guid? PaymentTermId,
    string PlaceOfSupplyStateCode,
    string DeliveryTerms,
    string TermsAndConditions,
    string InternalNotes,
    LineWrite[] Lines,
    ChargeWrite[] Charges,
    string IdempotencyKey,
    long Version = 0);

public sealed record QuoteFromEnquiryWrite(
    string PriceBasis,
    DateOnly ValidUntil,
    Guid? PaymentTermId,
    string PlaceOfSupplyStateCode,
    string DeliveryTerms,
    string TermsAndConditions,
    string InternalNotes,
    string IdempotencyKey,
    decimal? DiscountPercent = null);

public sealed record PublicOtpRequest(string Token, string Mobile);

public sealed record PublicDecisionRequest(
    string Token,
    string Mobile,
    string Otp,
    string Decision,
    string? RejectionReason);
