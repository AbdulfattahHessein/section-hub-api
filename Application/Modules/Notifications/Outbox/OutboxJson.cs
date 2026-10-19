using System.Text.Json;

namespace Application.Modules.Notifications.Outbox;

internal static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize<T>(T payload) => JsonSerializer.Serialize(payload, Options);

    public static object? Deserialize(string payload, Type type) =>
        JsonSerializer.Deserialize(payload, type, Options);
}
