### The original: every event updates one shared dictionary

```csharp
var stats = new ConcurrentDictionary<int, CampaignStats>();
Harness.ParallelFor(0, events.Length, i =>
{
    var e = events[i];
    stats.AddOrUpdate(e.CampaignId,
        id => Apply(new CampaignStats(id, 0, 0, 0, 0), e),
        (_, current) => Apply(current, e));
});
```

`Harness.ParallelFor` is `Parallel.For` when threads are available, and a plain loop in the browser (see the notice above). The code is correct: `AddOrUpdate` never loses an update, and `CampaignStats` is an immutable record, so no thread ever sees a half-updated value.

### What each event costs

For each of the **4,000,000 events** at the default size:

1. `Parallel.For` calls the loop body through a delegate, and the body allocates a closure (it captures `e`) plus the two lambdas passed to `AddOrUpdate`.
2. `AddOrUpdate` looks up the campaign, calls the update lambda, which builds a **new `CampaignStats`** with `with` (records are immutable), then tries to swap it in with a compare-and-swap against the old value. If another thread updated the same campaign in between, the swap fails and the whole thing is retried.

| At 4,000,000 events | Level 1 |
|---|---|
| Delegate calls | 4,000,000 body + 4,000,000 update |
| Allocated | ~864 MB (about 216 bytes per event) |
| Shared memory written per event | the dictionary entry of a campaign every core is also writing |

### Why more cores don't help

The traffic is skewed, as real traffic is: 40% of events belong to just 10 campaigns. So the cores constantly update the **same few entries**:

- **Contention and retries.** Two cores updating campaign 3 at the same time means one of them loses the swap and redoes its work.
- **Cache-line ping-pong.** A core can only write memory it holds exclusively in its cache. Every time another core writes the same entry, the 64-byte line holding it moves to that core, which costs about as much as a trip to main memory. The cores are busy, but mostly waiting for each other.
- **The allocator and the GC.** 864 MB of short-lived records and closures, allocated from every core at once, means frequent garbage collections that pause every thread.

Natively on an 8-core machine this level was only about 1.7× faster than running the same code on one thread. In the browser it runs on one thread, and you pay all of the bookkeeping with none of the parallelism.

> **Spot it in code review:** `Parallel.For`/`ForEach` whose body writes to something shared: a `lock`, a `ConcurrentDictionary`, an `Interlocked` counter, a shared list. If every iteration touches it, the loop is mostly serialized, however many cores you have.

Press **Run** to see the timing, then move on to level 2.
