### The original: every distance, sort, take 10

For each query the code builds a `Neighbor` for every product in the catalog (its id and squared distance), orders them by distance and then by id, and keeps the first 10. It's the definition of k-nearest neighbours, written down directly.

Letters for the lesson: **q** queries, **n** = 25,000 products, **d** = 32 dimensions, **k** = 10.

### Count the work

Per query:

- **25,000 distances** of 32 dimensions each: 800,000 subtract-multiply-adds. At 200 queries, **160 million**.
- **A sort of 25,000 results** to keep 10. .NET is smart here: `OrderBy(...).Take(10)` doesn't fully sort, it does a partial sort that only puts the first 10 in order. But it still copies all 25,000 keys into buffers, calls the key selectors for each, and partitions the whole array around pivots.
- **25,000 `Neighbor` values** produced through a `Select` delegate, plus the buffers LINQ allocates for the ordering.

That's **O(q · n · d)** for the distances plus O(q · n) for the selection. At the default 200 queries it takes about **115 ms**.

### Most of that work is obviously wasted

Two kinds of waste are hiding in there:

1. **We keep 10 and throw away 24,990.** Storing and ordering all of them is work we don't need. A small structure holding the best 10 so far is enough.
2. **Most products are nowhere near.** A query for a pair of running shoes measures, with all 32 dimensions, its distance to every phone case and garden chair in the shop. After the first few dimensions, it's already clear many of them can't be in the top 10.

Both lead to the same idea we've used before: **keep the best so far, and use it as a bound** to stop work that can't change the answer. That's level 2.

### Floating-point note

Every level adds up the squared differences in the same order (dimension 0 first, in a `float`), so all levels compute bit-identical distances and return exactly the same neighbours. If a level added them in a different order (with SIMD, for instance), distances would differ in the last bits and a near-tie could swap two neighbours. That's a real effect, not a bug: two vector libraries rarely agree on every tie.

> **Spot it in code review:** `OrderBy(distance).Take(k)` (or `Sort` then the first few) over a whole collection, per query. Any "find the closest k" that measures everything.

Press **Run** to see the timing, then move on to level 2.
