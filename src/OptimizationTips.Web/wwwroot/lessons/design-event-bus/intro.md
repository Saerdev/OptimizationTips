## The ticket

> **ORD-2207:** After the Black Friday campaign the order queue was 40 minutes behind at its worst. Profiling the consumer shows most of its CPU in `EventBus.Publish`: `RuntimeType.IsAssignableFrom`, `MethodBase.Invoke` and the garbage collector. The handlers themselves barely show up.

The order service reads messages from a queue (order placed, payment captured, order shipped, order cancelled) and turns each one into **domain events**: `OrderPlaced`, `StockReserved`, `PaymentCaptured` and so on. It doesn't call anything itself. It publishes the events on an in-process **event bus**, and whoever cares subscribes: revenue stats, inventory, best sellers, fulfilment, loyalty points, fraud checks, the ledger, search reindexing, emails, partner webhooks, the audit log. Thirteen subscribers today, and every quarter brings another.

The bus is the design everyone reaches for, and it's a good one. Publishers don't know who listens. A subscriber is any class with `[Subscribe]` methods; register it and the bus finds them by reflection. A handler for `IDomainEvent` receives every event, so the audit log and the webhooks never need updating when someone adds an event type. Events are small immutable structs.

What nobody looked at is what one `Publish` does: it checks every subscription to see if it wants the event, boxes the struct to pass it as an `object`, and calls each matching handler through reflection. At 300,000 messages that's about 440,000 events, each doing that work about six times.

### What you'll learn

- What a reflection-based dispatcher costs per event: type checks, `MethodInfo.Invoke`, argument arrays and boxing
- Moving reflection from the hot path to startup: delegates built once, handler lists cached per event type
- **Typed dispatch**: generic channels for struct events, with no boxing, no `Type` lookups and no allocations per event
- **Batched dispatch**: buffering events per type and handing each handler a span, one call per batch
- What each step gives up: automatic discovery, "subscribe to everything", and event ordering across types
