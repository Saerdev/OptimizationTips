## Takeaways

- **A clean abstraction hides what a call costs.** `GetById` looks like a method call and is a network round trip. Count the queries per request, not just the lines of code, and know your read/write ratio.
- **Skewed traffic is what makes caching work.** Here 2% of the catalog gets 99% of the reads. Measure how many distinct keys are read, and how often each one changes, before you size anything.
- **A decorator is the right place for a cache.** Same interface, wraps the real repository, and the service doesn't change. You can turn it off, test it on its own, and swap the policy.
- **Track the hit rate.** It's the one number that says whether a cache is doing anything. "Cleared on every write" looked like a cache and hit 50% of the time; precise invalidation hit 98%.
- **Invalidate what changed, not everything.** A write should evict the keys it affects. Clearing the whole cache makes every write cost a reload of the whole working set.
- **Every cache needs a bound.** An unbounded dictionary of entities grows with whatever anybody ever reads. LRU with a capacity chosen from the traffic keeps the hot set and lets one-off reads go.

### When *not* to bother

If the data changes about as often as it's read, a cache only adds stale-data risk. If reads are spread evenly over millions of keys, the hit rate will be low whatever you do. And if the database is fast and a page makes three queries, fix the queries first (indexes, fewer round trips) before adding a second copy of the data. When you do need a cache, prefer a tested one, such as `MemoryCache` with a `SizeLimit`, `HybridCache` or Redis, over your own `LruCache`.

### What this design costs you

- **Freshness becomes a promise you have to keep.** Level 1 was always right because it always asked. Level 3 is right only if every write goes through this service; a script, a second service or a manual `UPDATE` makes it serve stale prices. Teams add a TTL as a safety net for exactly this.
- **More states to reason about and test.** Hits, misses, evictions, invalidations and, with threads, races between a slow load and a write. Level 1 had none of them.
- **Memory you have to size.** The capacity is a tuning knob that's right for today's traffic and wrong after a big sale shifts it.
- **Harder debugging.** "The database says $19.99, the page says $24.99" is a bug report level 1 could never produce.

The original design is the right call when the database is cheap to ask compared with the rest of the request, when data must be fresh to the millisecond across several services, or when nobody has measured that the same keys are being asked for again and again.
