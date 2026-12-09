### Reflect once: delegates and a dispatch table

Same public API, same `[Subscribe]` attributes, same handler classes. Two things move off the hot path:

**1. Each handler becomes a delegate at registration.** `Register` still discovers methods by reflection, but then builds a typed delegate for each one with `Delegate.CreateDelegate`, once. Since the bus stores handlers of many event types in one list, each typed delegate is wrapped in an `Action<object>`:

```csharp
var typed = (Action<TEvent>)Delegate.CreateDelegate(typeof(Action<TEvent>), target, method);
return e => typed((TEvent)e);
```

Calling a delegate is an indirect call, a couple of nanoseconds, instead of a trip through `MethodInfo.Invoke` with an argument array.

**2. The matching subscriptions are cached per event type.** The first time an `OrderPlaced` is published, the bus runs the `IsAssignableFrom` scan once and stores the result in a `Dictionary<Type, Action<object>[]>`. Every later `OrderPlaced` is one dictionary lookup, then a loop over exactly the handlers that want it. Interface subscribers still work, because the scan still uses `IsAssignableFrom`. `Register` clears the table, so a subscriber added later is picked up.

| Per event | Level 1 | Level 2 |
|---|---|---|
| Type checks | 25 | 0 (one dictionary lookup by `Type`) |
| Handler calls | ~6 × `MethodInfo.Invoke` | ~6 × delegate + unbox |
| Allocations | 1 box + ~6 arrays | **1 box** |
| Time at 300,000 messages | ~110 ms | ~**20 ms** (5.6×) |

### The structure change

The bus now has two phases: **build** (register, reflect, make delegates, resolve per type) and **run** (look up, call). This is the same idea as compiling a regex once or building a middleware pipeline at startup: decide everything that doesn't depend on the individual event once, so the per-event path only does what's different each time.

### What's still slow

At about 45 ns per event, most of the remaining cost is the `object`:

- `Publish(object)` **boxes** every event: 440,000 heap allocations per run, just so the struct can travel as an `object`.
- `GetType()` plus a **dictionary lookup by `Type`**: hashing, a bucket walk and a comparison, for a question whose answer was known at compile time. At the call site `bus.Publish(new OrderPlaced(...))`, the compiler knows perfectly well it's an `OrderPlaced`.
- Each wrapper **unboxes** the event again, a type check and a copy.

The fix is to keep the type information the compiler already has, instead of throwing it away at `Publish(object)` and working it out again at run time.
