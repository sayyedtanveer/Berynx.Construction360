using System.Text.Json;
using Berynx.Domain.Onboarding;

namespace Berynx.Infrastructure.Persistence;

internal static class TenantSetupJson
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static Setup Decode(Tenant tenant) =>
        JsonSerializer.Deserialize<Setup>(tenant.Configuration, Json) ?? new Setup();

    public static string Encode(Setup setup) =>
        JsonSerializer.Serialize(setup, Json);
}
