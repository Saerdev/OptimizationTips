## Takeaways

- **An options object is a cache.** `JsonSerializerOptions` stores everything the serializer learns about your types. Create one per configuration, keep it in a `static readonly` field (or let the framework own it), and never create one per call.
- **"Equal settings share a cache" has fine print.** Since .NET 7 equal options share metadata, but a converter or naming policy created inline is a new object every time, so the options are never equal. Don't rely on the rescue.
- **Serialize the whole thing in one call, straight to UTF-8.** Per-item strings joined with `+=`, then converted to bytes, copy the response several times. `JsonSerializer.Serialize(stream, value, options)` writes the bytes once.
- **Hand-written writers trade safety for speed.** `Utf8JsonWriter` with pre-encoded names and a reused buffer removes reflection and allocations, but the JSON shape no longer follows your classes. Prefer the source generator in real projects.
- **Prove the bytes didn't change.** Compare the length and a checksum of the output, not just "it still parses". Order, number formats and escaping are part of the API.

### When *not* to bother

Level 2 is almost always the right place to stop: it's the idiomatic code, and it's where nearly all of the gain is. Go to level 3, or better the source generator, only when a profiler shows the serializer itself on the hot path of a high-traffic endpoint, and keep a test that pins the exact output. For a request that happens a few times a minute, even level 1's cost is invisible; fix it anyway when you see it, because a helper like `ToJson` spreads to every endpoint.
