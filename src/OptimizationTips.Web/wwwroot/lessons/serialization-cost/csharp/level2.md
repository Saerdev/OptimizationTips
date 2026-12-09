### One options instance, one call per page

Two changes:

```csharp
static readonly JsonSerializerOptions Json = new()
{
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
};

public static void WriteOrdersPage(List<Order> page, Stream body) =>
    JsonSerializer.Serialize(body, page, Json);
```

**The options live in a `static readonly` field.** The metadata for `Order` and `OrderLine` is built the first time and reused by every request after that, for the life of the process. An options instance becomes read-only once it has been used, and from then on it's safe to share between threads, so one instance per configuration is the right number. (In ASP.NET Core you'd usually configure this once in `AddJsonOptions` and let the framework pass it in.)

**The whole page is serialized in one call, straight to the stream.** The serializer writes UTF-8 into a pooled buffer and flushes it to the body; there's no string per order, no `+=`, and no `Encoding.UTF8.GetBytes` copy at the end. The array brackets and commas come from serializing a `List<Order>`, so the bytes are exactly the ones level 1 produced.

| Per request (25 orders) | Level 1 | Level 2 |
|---|---|---|
| Metadata builds | 25 sets | 0 (once per process) |
| Intermediate strings | 25 order strings + 25 joined copies + 1 UTF-8 copy | none |
| Allocated | ~1.3 MB | ~1 KB |
| Native time | 1.5–3 ms | ~30 µs |

This is the biggest win in the lesson, and it's a one-line change that any reviewer would approve. If you only take one thing from this lesson, take this one.

### How do we know the output didn't change?

The harness checksums every byte written to each response body and the description shows the total length and the checksum. Level 1, level 2 and level 3 must match exactly. When you change how a response is produced, compare bytes, not just "it parses": property order, number formatting and escaping are all part of the contract a client might depend on.

### What's left

The serializer still does generic work for every property of every object: it walks the metadata, calls a getter through a delegate, looks up the converter for the property's type, and checks for things we never use (reference handling, ignore conditions, polymorphism). Level 3 skips all of that by writing the fields directly.
