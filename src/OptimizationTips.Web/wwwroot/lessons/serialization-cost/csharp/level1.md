### The original: a new JsonSerializerOptions for every order

The endpoint looks harmless: loop over the page, turn each order into JSON with the shared helper, join them with commas inside `[` and `]`, and write the UTF-8 bytes to the body. The output is exactly right. The cost is hidden in the helper's one line.

### What an options object holds

`JsonSerializer` doesn't look at your classes from scratch on every call. The first time it meets a type with a given options instance, it builds **metadata** for it: it reflects over every property, applies the naming policy to each name, finds a converter for each property type, and, on .NET with dynamic code available, generates and compiles small getter methods so it can read properties fast. That work is stored **inside the options instance**, so the second call with the same instance is cheap.

Since .NET 7 the serializer even shares that cache between options objects with *equal* settings, so `new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }` alone is mostly rescued. But equality compares converters by reference, and the helper creates a **new `JsonStringEnumConverter`** every time. No two options objects are ever equal, so every call starts with an empty cache and rebuilds everything:

| At 150 requests × 25 orders | Level 1 |
|---|---|
| Options objects created | 3,750 |
| Metadata builds (`Order`, `List<OrderLine>`, `OrderLine`, the enum converter, ...) | 3,750 of each |
| Allocated per request | ~1.3 MB, for a 9.4 KB response |

That's **50–120 µs per order** natively in our runs, almost all of it spent preparing to serialize rather than serializing.

### The smaller costs

Joining with `+=` copies the response-so-far on every order: 25 strings of growing length per page, about 120,000 characters copied for 9,400 characters of JSON. Then the finished string (UTF-16, two bytes a character) is converted to a UTF-8 byte array, a third copy, and only then written. None of this compares to the metadata rebuilds, but it's all garbage the GC has to clean up between requests.

> **Spot it in code review:** `new JsonSerializerOptions`, `new Regex`, `new HttpClient` or any other "settings" or "engine" object created inside a method that runs per request or per item. The .NET analyzer rule **CA1869** flags the JSON case for exactly this reason.

Press **Run** to see the timing, then move on to level 2.
