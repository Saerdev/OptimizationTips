## Takeaways

- **A read that aggregates the domain model pays for the whole history.** Each refresh walked every order, line and refund placed so far: about 1.25 million order visits and 100 MB of allocations over one replay, to show numbers that changed by a handful of events since the last refresh.
- **Reads and writes want different shapes.** The domain model is shaped for changing one order safely. A dashboard asks for totals across all of them. Serving both from the same model makes one of them slow.
- **A read model is state shaped like the question.** Event handlers update it as changes happen (`book.Apply(e); dashboard.When(e);`), and reads just copy it out. That's a projection in event sourcing, a materialized view in a database, a denormalized table in a CRUD app.
- **Even a per-order read table helps a lot.** Storing each order's total once, as integer cents in a flat struct, made a refresh a tight loop: about 50× faster with the domain model untouched.
- **Running totals make reads independent of history.** When every tile is a sum or a count, fold each event into per-region totals and a read is O(regions): about 95× faster than the original, and what's left is the write side's own work.
- **Two copies of the truth need a way back.** A projection is only right if every change produces an event and every handler is correct. Keep the event history (or the source tables) so you can rebuild a projection when it drifts or when you add a tile.

### When *not* to bother

If the dashboard is opened a few times an hour, or there are a few hundred orders, querying the domain model (or the database, with a `GROUP BY`) is simpler and plenty fast. If the numbers may lag by a minute, recomputing the dashboard on a timer and caching the result gives most of the win with none of the event handlers. And if your database can maintain an indexed or materialized view for you, let it: that's a projection somebody else keeps correct.

### What this design costs you

The original design has one source of truth and no way for the dashboard to disagree with the orders: a new tile is one more line in a LINQ query, and it's right for all of history immediately. A projection gives that up. Every number now lives twice, and keeping them in sync is your code's job: every change must go through an event, handlers must be correct, idempotent and applied in order, and a new tile means new handler code, sometimes new per-order state, and a replay of past events to backfill it. Some questions (medians, top-N, "still waiting after 3 days") don't fold into running totals at all. Use projections for screens that are read far more often than their data changes and whose questions are known in advance; keep querying the domain model for admin pages, ad-hoc questions and anything read rarely.
