### A bounded LRU cache, invalidated per key

Two changes, both inside `CachingProductRepository`; `CatalogService` only passes it a capacity.

**1. A write invalidates the product it wrote.** `Update(id, ...)` now calls `cache.Remove(id)`. The next read of that product misses and loads the new row; every other product stays cached, because it didn't change. That's still exactly correct, as long as every write goes through this repository (more on that below).

**2. The cache has a size limit and an eviction policy.** `LruCache<TKey, TValue>` keeps at most `capacity` entries, ordered by when they were last used:

- a `Dictionary<TKey, LinkedListNode<...>>` finds an entry in O(1),
- a `LinkedList` keeps the entries in order of use, and a hit moves its node to the front,
- when the cache is full, `Set` drops the node at the back, the **least recently used** entry, to make room.

Every operation is O(1): a dictionary lookup and a few pointer updates. LRU suits traffic like this, where popularity changes slowly: popular products are touched constantly and stay near the front, and one-off reads from search results drift to the back and are evicted first.

### Choosing the size

The capacity comes from the traffic, not the catalog: 400 popular products plus room for some of the long tail, **500 entries**, 2.5% of the catalog. By the end of the run the cache is full, so eviction is really happening, and what it evicted were tail reads that nobody asked for again: with a capacity of 1,000 the number of database loads is exactly the same.

### Measured

| | Database loads | Hit rate | Time | |
|---|---|---|---|---|
| Level 1 | 39,605 | 0% | ~230 ms | |
| Level 2 | 19,940 | 49.7% | ~120 ms | 2× |
| Level 3 | **670** | **98.3%** | ~7.5 ms | **31×** |

The 670 loads left are the floor for any cache with these rules: the first read of each popular product (~400), the tail products read once (~200), and the re-reads after the ~100 writes that hit a popular product. They're about half of the 7.5 ms. The other half is the 39,000 hits, each a dictionary lookup and a linked-list move behind two interface calls: well under 100 ns, which only looks significant because our "database" is so fast. Next to a real 0.5 ms round trip it's nothing. In production terms, the morning's 20 seconds of waiting on the database become about a third of a second.

### What it costs

- **Correctness now depends on every write going through `Update`.** If another service writes to the products table directly, this cache serves the old row until it's evicted. The usual answers are a short time-to-live on every entry as a safety net, or having the database publish change events that the cache listens to.
- **Concurrency.** With many threads, a read can load the old row, a write can invalidate, and then the read stores the old row it loaded. Real caches (`MemoryCache`, `HybridCache`, Caffeine, Redis with versioned keys) deal with this; a hand-written one needs a lock or version numbers.
- **One cache per server.** With ten instances, each has its own copy and its own misses, and a write on one doesn't invalidate the others. That's when a shared cache or broadcast invalidation earns its complexity.
