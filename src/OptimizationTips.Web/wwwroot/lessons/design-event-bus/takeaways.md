## Takeaways

- **Reflection belongs at startup.** Discovering handlers by attribute is a fine developer experience; doing the discovery's work (type checks, `Invoke`) per event is not. Build delegates once and keep them.
- **Don't re-answer the same question per message.** "Which handlers want an `OrderPlaced`?" has the same answer every time. Resolve it once per type, or let the type system answer it at compile time.
- **`object` throws type information away.** `Publish(object)` boxes every struct, and the bus then spends work recovering the type the compiler already knew. Generic `Publish<T>` keeps it, with no box and no `Type` lookup.
- **A static field of a generic class is a per-type slot.** `EventTypeId<T>.Value` gives every event type a dense index for free; for struct `T` the JIT specializes the code, so it's a constant.
- **Batch to cut per-call overhead.** When handlers are tiny, the call is the cost. One call per batch with a span turns thousands of indirect calls into a few tight loops.
- **Count allocations per event.** Level 1 made about 7 heap objects per event, 100 MB per run. Level 3 makes none.

### When *not* to bother

If you publish a few hundred events per second and the handlers write to a database, a reflection-based bus is invisible next to the I/O: keep the most convenient API. Use an existing library (MediatR, MassTransit's mediator, Wolverine) rather than a hand-written bus when you need pipelines, scoped handlers or retries. Batching is only worth it for high-volume streams where handlers can tolerate delay and reordering.

### What this design costs you

- **Automatic discovery.** Levels 1 and 2 find `[Subscribe]` methods on their own; levels 3 and 4 need a line of wiring per handler. More code, though it's also easier to see who listens to what. Source generators can bring discovery back without reflection at run time.
- **Subscribing to an interface.** "Every `IDomainEvent`" becomes a list of event types. Add a new event and forget the audit log's line, and it silently misses events. Guard it with a test.
- **Generality.** Level 3's bus only carries struct `IDomainEvent`s; you can't publish an arbitrary object any more.
- **Ordering and latency (level 4).** Batched handlers see events grouped by type and up to a batch late. Anything that depends on cross-type order needs sequence numbers or per-event dispatch.

The original design is the right call for low-volume events, plugin systems where handlers really are discovered at run time, and early in a project when the set of events is still changing every week.
