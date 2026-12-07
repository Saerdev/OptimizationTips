### Run the query once with ToList()

Adding `.ToList()` to the end of the query runs it **immediately, exactly once**, and stores the results in a `List<Ticket>`. From then on:

- `urgent.Count` is a property that reads a stored number.
- Indexing or `foreach` walks an array in memory; nothing is filtered or sorted again.

The code barely changes, but the amount of work does:

| | Filter checks at 4,000 tickets | Sorting work |
|---|---|---|
| Level 1 | ~9.6 million | ~1,200 passes over the matches |
| Level 2 | 4,000 | ~1,200 passes over the matches |
| Level 3 | 4,000 | one sort of 1,200 items ≈ 12,000 comparisons |

That takes the method from **O(n²)** down to **O(n log n)**, the cost of a single sort. Double the tickets and the time roughly doubles.

### ToList or ToArray?

Either is fine. `ToArray()` is marginally leaner when you won't add to the result; `ToList()` is more common and lets you add items afterwards. What matters is that you *materialize* the query before using it more than once. With a list, a `for` loop with `urgent[i]` is just as fast as `foreach`; the problem was never the `for` loop, it was what `Count()` and `ElementAt()` did on a deferred query.

### A related trap

```csharp
if (urgent.Any())                         // runs the query
    foreach (var t in urgent) { ... }     // runs it again
```

Twice isn't a disaster for in-memory data, but with Entity Framework each enumeration is a separate database query. Materialize first, then check `Count > 0`.

### Can you go further?

You could replace LINQ with a hand-written loop and `Array.Sort` on precomputed keys. When we measured that here, the gain was small and inconsistent: LINQ's sort already computes each key once and is well optimized. Once the accidental re-runs are gone, the query is rarely the bottleneck. Profile before rewriting it.
