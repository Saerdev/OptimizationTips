using System.Text.Json;
using System.Text.Json.Serialization;

public static class Solution
{
    // GET /orders?page=N: the page as a JSON array, written to the response body.
    public static void WriteOrdersPage(List<Order> page, Stream body)
    {
        string json = "[";
        for (int i = 0; i < page.Count; i++)
        {
            if (i > 0) json += ",";
            json += ToJson(page[i]);
        }
        json += "]";

        body.Write(Encoding.UTF8.GetBytes(json));
    }

    // The team's helper, used all over the API: camelCase property names, like the front end expects.
    static string ToJson<T>(T value) =>
        JsonSerializer.Serialize(value, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }, // "shipped", not 2
        });
}
