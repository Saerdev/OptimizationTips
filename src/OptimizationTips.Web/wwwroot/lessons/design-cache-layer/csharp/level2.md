### A caching decorator, cleared on every write

The cache arrives as a **decorator**: `CachingProductRepository` implements the same `IProductRepository`, wraps the real one, and keeps a `Dictionary<int, Product>`. `GetById` returns the cached product if there is one, and otherwise loads it and remembers it. `CatalogService` changes in one place, the constructor that puts the pieces together, and nothing that calls the service knows the cache exists. This is the repository interface paying off.

Products are immutable records, so handing the same instance to every caller is safe: nobody can change a cached product behind the cache's back.

The interesting decision is the write. After `Update(id, ...)` some cached product may be stale. The simplest rule that's obviously correct is `cache.Clear()`: after any write, forget everything. No stale data can survive, and you don't have to think about which entries a write affects. For a first version that's a reasonable choice, and it is correct: every level returns exactly the same answers.

### What it buys, measured

| | Database loads | Hit rate | Time |
|---|---|---|---|
| Level 1 | 39,605 | 0% | ~230 ms |
| Level 2 | 19,940 | **49.7%** | ~120 ms |

The hit rate (printed to the console when you press **Run**) is the share of reads that never reached the database. Half the queries are gone: **2×** faster.

### Why only half

A write arrives about every 100 requests, and each one empties the cache. So no entry lives longer than ~100 reads, and after every clear the cache fills up again from nothing: each popular product read in the next 100 requests is a miss the first time. When a write comes in, the cache holds only about 50–60 products, and they all go.

Now look at what the writes are: three out of four are for products that were **not in the cache at all**. Clearing everything because of them throws away dozens of perfectly valid entries to protect against staleness that can't happen.

### What's still wrong

- **Invalidation is far too coarse.** A write doesn't cost one reload, it costs reloading the whole working set.
- **It's unbounded.** At night the stock feed is quiet and nothing clears the cache. Every product anybody reads stays, and a crawler walking the catalog fills it with all 20,000 products and their strings, for good. In a real service, an unbounded dictionary of entities is a memory leak with a delay.

Level 3 fixes both: invalidate precisely, and keep a limit.
