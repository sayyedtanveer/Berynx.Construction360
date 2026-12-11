using Berynx.Domain.Tenancy;

namespace Berynx.Domain.Masters;

public sealed class M03Driver : ITenantOwned
{
    public Guid TenantId { get; set; }
    public Guid DriverId { get; set; }
    public string Name { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string LicenceNumber { get; set; } = "";
    public DateOnly LicenceExpiresOn { get; set; }
    public Guid? VehicleId { get; set; }
    public bool IsActive { get; set; } = true;
    public long Version { get; set; } = 1;
}
