using System.Text;
using System.Text.Json;
using Berynx.Domain.IdentityAccess;
using Berynx.Infrastructure.Persistence;

namespace Berynx.Infrastructure.IdentityAccess;

internal static class IdentityAccessAuditHelper
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    internal static void AddNotification(
        BerynxDbContext db,
        Guid tenantId,
        Guid recipientId,
        string kind,
        Guid entityId,
        object payload) =>
        db.Add(new M02Notification
        {
            TenantId = tenantId,
            NotificationId = Guid.NewGuid(),
            RecipientUserId = recipientId,
            Kind = kind,
            EntityId = entityId,
            Payload = JsonSerializer.Serialize(payload, Json),
            CreatedAt = DateTimeOffset.UtcNow
        });

    internal static void Audit(
        BerynxDbContext db,
        Guid tenantId,
        M02User actor,
        string action,
        string entity,
        Guid? entityId,
        object? before,
        object? after,
        string? reason = null) =>
        db.Add(new M02AuditEvent
        {
            TenantId = tenantId,
            EventId = Guid.NewGuid(),
            ActorUserId = actor.UserId,
            ActorSubject = actor.ProviderSubject ?? actor.UserId.ToString(),
            Action = action,
            EntityType = entity,
            EntityId = entityId,
            Before = before is null ? "{}" : JsonSerializer.Serialize(before, Json),
            After = after is null ? "{}" : JsonSerializer.Serialize(after, Json),
            Reason = reason,
            At = DateTimeOffset.UtcNow
        });

    internal static object UserSnapshot(M02User user) => new
    {
        user.Email,
        user.Mobile,
        user.DisplayName,
        user.Status,
        user.InviteExpiresAt,
        user.Version
    };

    internal static object RoleSnapshot(M02Role role, IEnumerable<string> permissions) => new
    {
        role.Name,
        role.Description,
        role.IsSystem,
        role.Version,
        permissions
    };

    internal static string RedactFinancial(string json)
    {
        using var document = JsonDocument.Parse(json);
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
            WriteRedacted(writer, document.RootElement);
        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static void WriteRedacted(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    var name = property.Name.Replace("_", "", StringComparison.Ordinal)
                        .Replace("-", "", StringComparison.Ordinal);
                    if (name.Contains("cost", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("margin", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("profit", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("purchase", StringComparison.OrdinalIgnoreCase) ||
                        name.Contains("price", StringComparison.OrdinalIgnoreCase) ||
                        name.EndsWith("rate", StringComparison.OrdinalIgnoreCase))
                        continue;
                    writer.WritePropertyName(property.Name);
                    WriteRedacted(writer, property.Value);
                }
                writer.WriteEndObject();
                break;
            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                    WriteRedacted(writer, item);
                writer.WriteEndArray();
                break;
            default:
                element.WriteTo(writer);
                break;
        }
    }
}
