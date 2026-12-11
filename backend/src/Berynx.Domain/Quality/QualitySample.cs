using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Quality;

public sealed class M19QualitySample : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid SampleId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public Guid BranchId { get; set; }
    public Guid TripId { get; set; }
    public Guid PourId { get; set; }
    public Guid SalesOrderId { get; set; }
    public Guid SalesOrderLineId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid ProductId { get; set; }
    public string SampleNumber { get; set; } = "";
    public string MaterialType { get; set; } = "";
    public string GradeSnapshot { get; set; } = "";
    public DateTimeOffset CastAt { get; set; }
    public int CubeCount { get; set; }
    public Guid OwnerUserId { get; set; }
    public string Status { get; set; } = "Scheduled";
    public DateTimeOffset CreatedAt { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    // Lot / heat certificate traceability (BR-M19-lot)
    public string? LotNumber { get; set; }
    public string? HeatNumber { get; set; }
    public string? BatchReference { get; set; }
    public string? MaterialGrade { get; set; }
    public string? MillCertificateReference { get; set; }

    public long Version { get; set; } = 1;
}
