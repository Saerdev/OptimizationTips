### Write the fields by hand into a reused buffer

`Utf8JsonWriter` is the low-level writer the serializer itself uses. Calling it directly means the shape of the JSON is in our code instead of being discovered by reflection:

```csharp
writer.WriteStartObject();
writer.WriteNumber(Id, order.Id);
writer.WriteString(CustomerName, order.CustomerName);
writer.WriteString(CreatedAt, order.CreatedAt);
writer.WriteString(Status, StatusNames[(int)order.Status]);
...
```

Three things make this cheap:

- **No metadata at run time.** Each property is a direct field read and a direct write call: no getter delegate, no converter lookup, no option checks.
- **Pre-encoded names.** `JsonEncodedText.Encode("customerName")` turns each property name into escaped UTF-8 bytes once, in a static field, so writing a name is a copy. The enum names are encoded the same way, once per value, with the same camelCase rule the converter used.
- **One buffer per thread, reused.** The `ArrayBufferWriter<byte>` and the writer are created on the first request a thread serves, then `ResetWrittenCount()` and `Reset(buffer)` start them over for the next one. After the first request, the endpoint allocates nothing.

| Per request (25 orders) | Level 2 | Level 3 |
|---|---|---|
| Work per property | metadata walk, getter delegate, converter | one write call |
| Allocated | ~1 KB | 0 after the first request |
| Native time | ~30 µs | ~17 µs |

The gain over level 2 is real but much smaller than level 2's gain over level 1: the serializer was already doing the same UTF-8 formatting for numbers and dates, and that formatting is most of what's left.

### Same bytes, on purpose

The writer and the serializer share their formatting code, so `WriteNumber` writes a `decimal` like `129.90` exactly as the serializer did, and `WriteString` writes a `DateTime` in the same ISO 8601 form. The default writer options also escape text with the same default encoder. The order of the calls matches the order the properties are declared in, which is the order the serializer uses. The checksum proves it.

### The trade-offs

This is the level to be careful with. The JSON shape now lives in two places, the classes and this method, and nothing keeps them in sync: add a property to `Order` and the endpoint silently leaves it out. Renaming a property no longer renames the JSON. Tests that compare against a known response, like this harness does, become essential.

The reused buffer is per thread (`[ThreadStatic]`) because two requests on two threads must never share it. That works for synchronous code; if the method ever `await`s while writing, it can resume on another thread, and you'd use a pooled buffer per request instead.

In a normal project the better middle ground is the **System.Text.Json source generator** (`[JsonSerializable]`), which writes code much like this at build time from your classes, so it stays in sync. It doesn't run in this page's compiler, which is why you see the hand-written version here.
