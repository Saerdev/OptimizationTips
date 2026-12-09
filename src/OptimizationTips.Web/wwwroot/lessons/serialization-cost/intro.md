## The ticket

> **API-530:** `GET /orders` p95 latency went from 40 ms to 300 ms after the order history page shipped, and the API pods are pinned at 100% CPU. The database is fine. Profiles show most of the time inside System.Text.Json.

The order history page asks the API for one page of orders at a time: 25 orders with their lines, as a camelCase JSON array. The endpoint already has the orders in memory (they come from a cache), so all it does is turn them into JSON and write the bytes to the response.

It does that with the team's `ToJson` helper, which everyone uses because it gets the settings the front end expects: camelCase names, and enums as strings (`"shipped"`, not `2`). The helper is one line, and it creates a fresh `JsonSerializerOptions` every time it's called. The endpoint calls it once per order and glues the strings together.

At a few requests a second nobody noticed. The order history page made it a few hundred, and serialization became the busiest code in the service.

### What you'll learn

- What a `JsonSerializerOptions` instance really holds, and why creating one per call can throw away all of the serializer's work
- Why one call for the whole page, straight to UTF-8, beats many small strings joined together
- Writing JSON by hand with `Utf8JsonWriter` into a reused buffer, and what you give up to do it
- How to prove an optimization didn't change the bytes on the wire
