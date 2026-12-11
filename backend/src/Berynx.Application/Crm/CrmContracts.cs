namespace Berynx.Application.Crm;

public sealed record EnquiryLineWrite(
    Guid ProductId,
    decimal Quantity,
    string UnitCode,
    string? RmcGrade = null,
    string? RmcSlumpBand = null,
    string? RmcAdmixtureCode = null,
    string? RmcPumpType = null);

public sealed record EnquiryWrite(
    string Source,
    Guid? ContactId,
    Guid? CustomerPartyId,
    Guid? SiteId,
    Guid? BranchId,
    EnquiryLineWrite[] Lines,
    DateOnly? RequiredBy,
    decimal? ExpectedValue,
    string Priority,
    DateTimeOffset? NextActionAt,
    string Notes,
    string IdempotencyKey,
    Guid? OwnerUserId = null,
    bool ConfirmDuplicate = false,
    long Version = 0);

public sealed record StatusWrite(
    string Status,
    string? LostReason,
    long Version,
    DateTimeOffset? NextActionAt = null,
    Guid? SalesOrderId = null);

public sealed record AssignmentWrite(Guid OwnerUserId, string Reason, long Version);

public sealed record ActivityWrite(
    string Kind,
    string Channel,
    string Outcome,
    string Notes,
    DateTimeOffset? NextActionAt,
    string NextAction);

public sealed record FollowUpWrite(DateTimeOffset NextActionAt, string NextAction, string Outcome, long Version);

public sealed record AssignmentRuleWrite(
    string Source,
    string? RegionStateCode,
    Guid OwnerUserId,
    int Priority,
    bool IsActive,
    long Version = 0);

public sealed record BulkReassignment(Guid EnquiryId, Guid NewOwnerUserId, long Version);
