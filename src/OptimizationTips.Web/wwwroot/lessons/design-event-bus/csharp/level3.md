### A generic channel per event type

The bus becomes generic all the way through:

```csharp
public void Subscribe<T>(Action<T> handler) where T : struct, IDomainEvent
public void Publish<T>(T domainEvent) where T : struct, IDomainEvent
```

Each event type gets its own **channel**: an `Action<T>[]` of exactly its handlers. To find it without a `Dictionary<Type, ...>`, every event type gets a small integer id the first time it's used, `EventTypeId<T>.Value`. A static field of a generic class exists once per `T`, and for a struct `T` the JIT compiles a separate copy of `Publish<T>` in which that id is effectively a constant. Publishing is: read the channel at that index, call each `Action<T>` with the struct. No `GetType()`, no hashing, no box, no unbox, no allocation.

The publishing code in `OrderService.Run` is the same text as before: `bus.Publish(new OrderPlaced(...))` now binds to `Publish<OrderPlaced>`, so the call sites didn't change.

### What changed in the structure

Reflection is gone entirely, and with it the attributes. Subscriptions are written out in `OrderService.Run`:

```csharp
bus.Subscribe<OrderPlaced>(revenue.On);
bus.Subscribe<OrderPlaced>(audit.Record);
```

This is the biggest design change of the lesson, and it cuts both ways. The wiring is now in one place, checked by the compiler, and you can read who listens to what. But "subscribe to `IDomainEvent`" no longer exists: the audit log and the webhooks are generic methods (`Record<T>(T e) where T : struct, IDomainEvent`, which reads `e.OrderId` without boxing), and they're subscribed **once per event type, by name**. Add a seventh event type and forget those two lines, and the audit log silently misses it. A unit test that checks every `IDomainEvent` type has an audit subscription is the usual safety net.

| Per event | Level 2 | Level 3 |
|---|---|---|
| Find the handlers | `GetType()` + dictionary by `Type` | one array read |
| Allocations | 1 box | **none** |
| Handler calls | ~6 × wrapper + unbox + delegate | ~6 × delegate |
| Time at 300,000 messages | ~20 ms | ~**6.8 ms** (16× level 1) |

The run now allocates nothing per event: the garbage collector, which was busy in levels 1 and 2, has nothing to do.

### What's left

About 15 ns per event, and most of it is now the delegate calls: each event goes through ~6 indirect calls, each to a handler that does one addition or one array increment. A delegate call can't be inlined, so the CPU jumps out and back 2.6 million times per run, to do a few nanoseconds of work each time. Making the call cheaper isn't possible; making fewer of them is.
