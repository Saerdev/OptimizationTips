## Takeaways

- **A navigation property is a query.** `order.Customer` reads like a field, but on first access it's a database round trip. Inside a loop over n entities that's n round trips: the N+1 problem, with no loop of queries anywhere in the code.
- **Count round trips, not rows.** Levels 1 and 2 send exactly the same 97,054 rows. Level 2 is about 6× faster because it sends them in 5 queries instead of 26,962. On a real network, where a round trip is 0.2–1 ms, that's the difference between seconds and milliseconds.
- **An identity map removes repeats, not round trips.** It stops the same customer being loaded twice, but data that belongs to one parent (an order's lines) still needs one trip per parent.
- **Eager loading is batching with a domain model on top.** Load each kind of related entity with one `WHERE Id IN (...)` query for the whole set, before the use case walks the graph. In EF that's `Include`/`ThenInclude`, optionally as split queries.
- **Reads don't need entities.** Entities protect invariants when data changes. A report changes nothing, so a read query that returns just the columns it needs skips the mapping, the identity map and most of the allocations.
- **Let the database join.** Following relationships is what indexes and query planners are for. Doing it in the application means shipping every row of every table involved.

### When *not* to bother

For a screen that shows one order and its lines, lazy loading costs two or three queries and keeps the code simple: leave it. If a use case touches a few dozen entities, eager loading is plenty, and a hand-written read query isn't worth a second code path. And if the report runs once a night in a background job, a few seconds may be fine; this ticket exists because a person is waiting.

### What this design costs you

The original design's strength is that use cases know nothing about storage: anyone can write `order.Customer.Region.Name`, and adding a relationship is one property. Eager loading gives some of that up: each use case must declare what it will touch, and forgetting silently brings back the slow path. A read query gives up more: the report now depends on the table layout, repeats a little business logic (how a line's amount is computed), and needs a database integration test to be trusted. That's why most teams keep the entity model for **writes** and for screens that edit one aggregate, where it is both clear and cheap, and write read queries only for the lists, reports and dashboards that touch thousands of rows.
