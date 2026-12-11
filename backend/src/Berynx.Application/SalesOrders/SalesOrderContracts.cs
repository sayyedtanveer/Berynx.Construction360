namespace Berynx.Application.SalesOrders;

public sealed record M06DirectLineWrite(
    Guid ProductId,
    decimal Quantity,
    string UnitCode,
    decimal? Rate,
    decimal DiscountPercent,
    string? RmcGrade = null,
    string? RmcSlumpBand = null,
    string? RmcAdmixtureCode = null,
    string? RmcPumpType = null);

public sealed record M06ChargeWrite(Guid? ChargeTypeId, string Description, decimal Amount);

public sealed record M06DirectOrderWrite(
    Guid CustomerPartyId,
    Guid? SiteId,
    Guid? BranchId,
    DateOnly OrderDate,
    string OrderType,
    string PriceBasis,
    DateOnly? RateValidityUntil,
    Guid? PaymentTermId,
    string PaymentTerms,
    string DeliveryTerms,
    string CustomerPoNumber,
    DateOnly? CustomerPoDate,
    string? CustomerPoAttachmentReference,
    string Notes,
    string PlaceOfSupplyStateCode,
    M06DirectLineWrite[] Lines,
    M06ChargeWrite[] Charges,
    string IdempotencyKey);

public sealed record M06QuoteOrderLine(Guid QuotationLineId, decimal? Quantity);

public sealed record M06QuoteOrderWrite(
    M06QuoteOrderLine[]? Lines,
    string IdempotencyKey,
    string? CustomerPoNumber = null,
    DateOnly? CustomerPoDate = null,
    string? CustomerPoAttachmentReference = null,
    DateOnly? RateValidityUntil = null,
    string? Notes = null);

public sealed record M06ConfirmWrite(long Version, string? OverrideReason);

public sealed record M06ScheduleLineWrite(
    Guid SalesOrderLineId,
    decimal Quantity,
    DateOnly DeliveryDate,
    string? TimeWindow,
    Guid? SiteId,
    Guid? PreferredPlantId,
    string? OperationalNotes);

public sealed record M06ScheduleWrite(long Version, M06ScheduleLineWrite[] Rows);

public sealed record M06StatusWrite(long Version, string Reason);

public sealed record M06AmendmentLine(Guid LineId, decimal? OrderedQuantity, decimal? Rate);

public sealed record M06AmendmentWrite(
    long Version,
    string Reason,
    Guid? SiteId,
    M06AmendmentLine[] Lines);

public sealed record M06ApplyAmendmentWrite(long Version);

public sealed record M06ToleranceWrite(long Version, decimal RmcPercent, decimal SteelPercent);
