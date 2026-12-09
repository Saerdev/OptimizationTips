using System.Text.Json;
using System.Text.Json.Serialization;

public static class Solution
{
    // Built once and shared by every request. Options are thread-safe once they've been used,
    // and the metadata the serializer builds for each type is cached on this instance.
    static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    // GET /orders?page=N: the whole page in one call, written as UTF-8 straight into the body.
    public static void WriteOrdersPage(List<Order> page, Stream body) =>
        JsonSerializer.Serialize(body, page, Json);
}
