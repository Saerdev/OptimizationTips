### The original: scan, box, reflect

`Register(subscriber)` looks through the subscriber's public methods for `[Subscribe]`, and stores one `Subscription(EventType, Target, Method)` per handler: 25 handlers from 13 subscribers. `Publish(object e)` then does the obvious thing:

```csharp
foreach (var subscription in subscriptions)
    if (subscription.EventType.IsAssignableFrom(eventType))
        subscription.Method.Invoke(subscription.Target, [domainEvent]);
```

`IsAssignableFrom` is what makes interface subscribers work: `AuditLog.On(IDomainEvent e)` matches every event without anyone listing them. It's flexible, short, and close to how many open-source buses started.

### What one Publish costs

| Per event (×440,000 at 300,000 messages) | |
|---|---|
| Box the struct into an `object` | 1 allocation |
| `IsAssignableFrom` against every subscription | 25 type checks |
| `MethodInfo.Invoke` for each match | ~6 reflective calls |
| An `object[]` for each call's argument | ~6 allocations |

That's about **11 million type checks** and **3 million allocations** per run, roughly 100 MB of short-lived garbage, for events whose handlers mostly add a number to a field. It takes about **110 ms** at the default size, **250 ns per event**.

The costs pile up in a few places:

- **The scan is O(s) for s subscriptions, per event.** Most checks say no: `StockReserved` wants 5 of the 25 handlers. Every new subscriber makes every publish slower, even for events it doesn't care about.
- **Reflection is a slow call.** `MethodInfo.Invoke` checks the arguments against the parameters, unboxes the struct, and goes through a generic invoker. Modern .NET has made it much faster than it was, but it's still many times the cost of a direct call, and it can't be inlined.
- **Boxing.** The events are structs so they'd be cheap, but `Publish(object)` copies each one to the heap. The argument array is another heap object per handler call. Both become work for the garbage collector.

### Why the design leads here

Every part is a reasonable choice: an attribute is friendlier than registration code, `object` is the most general parameter type, and checking assignability is what makes subscribing to an interface work. The problem is *when* the work happens. All of the questions the bus answers (which handlers want an `OrderPlaced`? how do I call them?) have the same answer every time, and the bus works them out again for every single event.

> **Spot it in code review:** reflection (`GetMethods`, `IsAssignableFrom`, `Invoke`, `GetCustomAttribute`) inside a method that runs per message, request or event. Reflection is fine for building something at startup; on the hot path it means the same question is being answered over and over.
