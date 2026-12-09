using System.Buffers;
using System.Text.Json;

public static class Solution
{
    // The property names, camelCase, encoded to UTF-8 once.
    static readonly JsonEncodedText Id = JsonEncodedText.Encode("id");
    static readonly JsonEncodedText CustomerName = JsonEncodedText.Encode("customerName");
    static readonly JsonEncodedText CreatedAt = JsonEncodedText.Encode("createdAt");
    static readonly JsonEncodedText Status = JsonEncodedText.Encode("status");
    static readonly JsonEncodedText Total = JsonEncodedText.Encode("total");
    static readonly JsonEncodedText Lines = JsonEncodedText.Encode("lines");
    static readonly JsonEncodedText Sku = JsonEncodedText.Encode("sku");
    static readonly JsonEncodedText Description = JsonEncodedText.Encode("description");
    static readonly JsonEncodedText Quantity = JsonEncodedText.Encode("quantity");
    static readonly JsonEncodedText UnitPrice = JsonEncodedText.Encode("unitPrice");

    // The enum values as the front end expects them, indexed by the enum value.
    static readonly JsonEncodedText[] StatusNames =
        [.. Enum.GetValues<OrderStatus>().Select(s => JsonEncodedText.Encode(JsonNamingPolicy.CamelCase.ConvertName(s.ToString())))];

    // One buffer and one writer per thread, reused by every request that thread serves.
    [ThreadStatic] static ArrayBufferWriter<byte> buffer;
    [ThreadStatic] static Utf8JsonWriter writer;

    // GET /orders?page=N, written field by field: no reflection, no intermediate strings.
    public static void WriteOrdersPage(List<Order> page, Stream body)
    {
        buffer ??= new ArrayBufferWriter<byte>(64 * 1024);
        buffer.ResetWrittenCount();
        if (writer == null) writer = new Utf8JsonWriter(buffer);
        else writer.Reset(buffer);

        writer.WriteStartArray();
        foreach (var order in page)
        {
            writer.WriteStartObject();
            writer.WriteNumber(Id, order.Id);
            writer.WriteString(CustomerName, order.CustomerName);
            writer.WriteString(CreatedAt, order.CreatedAt);
            writer.WriteString(Status, StatusNames[(int)order.Status]);
            writer.WriteNumber(Total, order.Total);
            writer.WriteStartArray(Lines);
            foreach (var line in order.Lines)
            {
                writer.WriteStartObject();
                writer.WriteString(Sku, line.Sku);
                writer.WriteString(Description, line.Description);
                writer.WriteNumber(Quantity, line.Quantity);
                writer.WriteNumber(UnitPrice, line.UnitPrice);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        writer.WriteEndArray();
        writer.Flush();

        body.Write(buffer.WrittenSpan);
    }
}
