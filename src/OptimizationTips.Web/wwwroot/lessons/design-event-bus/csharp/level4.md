### Batched dispatch

The queue already delivers messages in batches, so the bus can too. Each channel becomes a `Channel<T>` with a buffer:

- `Publish<T>(e)` **appends** the struct to its channel's `T[]` buffer. That's all: no handler runs yet.
- `Flush()` walks the channels and calls each handler **once** with a `ReadOnlySpan<T>` of everything buffered, then resets the count. `OrderService.Run` flushes after every 512 messages.

Handlers take a batch:

```csharp
public void On(ReadOnlySpan<OrderPlaced> batch) { foreach (ref readonly var e in batch) RevenueCents += e.AmountCents; }
public void On(ReadOnlySpan<OrderShipped> batch) => EmailsQueued += batch.Length;
```

Per batch of 512 messages (about 750 events) that is at most 35 delegate calls, one per subscription, instead of about 4,500. Inside each one, the handler runs a tight loop over a contiguous array of small structs: the loop and the field it adds to stay in registers, the next events are already in cache, and handlers that only count don't loop at all.

| At 300,000 messages | Time | vs level 1 |
|---|---|---|
| Level 1: scan, box, `Invoke` | ~110 ms | |
| Level 2: cached delegates per `Type` | ~20 ms | 5.6× |
| Level 3: generic channels | ~6.8 ms | 16× |
| Level 4: batched channels | **~3.3 ms** | **~33×** |

What's left is mostly turning messages into events and appending them, about 8 ns per event in total.

### What batching gives up

**Ordering across event types.** Within one type, handlers see events in the order they were published. Across types they don't: a flush delivers all the `OrderPlaced` events of the batch, then all the `StockReserved`, and so on. Every handler in this service is fine with that, because each only adds up its own events: the totals come out identical to level 1, which the harness checks. But a handler that needs "the shipment came after the payment" can't rely on delivery order any more. It needs a sequence number in the events, or has to stay on per-event dispatch.

**Latency.** An event now waits up to one batch before anyone sees it. For statistics, search reindexing and webhooks that's fine; for "reserve the stock before taking the payment" it may not be.

**Handlers change shape.** Every handler takes a span. That's more code than `On(OrderPlaced e)`, and the simple per-event version is often what you want for rare events. Real systems mix both: per-event channels for commands and rare events, batched channels for high-volume telemetry-like streams. This is also how game engines and data pipelines dispatch work: queue by type, then process each type's batch in a loop.
