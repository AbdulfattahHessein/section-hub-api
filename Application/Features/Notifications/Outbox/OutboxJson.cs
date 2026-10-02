using System.Text.Json;
using System.Text.Json.Serialization;

namespace Application.Features.Notifications.Outbox;

public static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
