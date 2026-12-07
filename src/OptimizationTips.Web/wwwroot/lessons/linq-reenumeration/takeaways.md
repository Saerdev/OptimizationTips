## Takeaways

- **A LINQ query is a recipe, not a result.** `Where`, `Select`, `OrderBy` and friends only describe the work. It runs every time something enumerates the query: a `foreach`, `Count()`, `Any()`, `First()`, `ElementAt()`, `ToList()`, `Sum()`, …
- **Enumerating it in a loop multiplies the cost.** `for (i < query.Count())` plus `query.ElementAt(i)` reruns the filter and the sort on every iteration, turning an O(n log n) job into O(n²) or worse.
- **Materialize once when you'll use the results more than once.** `ToList()` or `ToArray()` runs the query a single time and gives you a collection with a real `Count` and fast indexing.
- **Keep sorts deterministic.** If two items can have the same sort key, add a tie-breaker (`ThenBy(t => t.Id)`); otherwise the order may change between runs or after a refactor.
- **`ToList()` only materializes what comes before it.** Anything chained after it (`OrderBy`, `Where`, `Select`) is deferred again. Put it at the end of the query, where you need the finished results.

### When *not* to bother

Enumerating a query twice isn't a crime: calling `Any()` and then `foreach` over a small in-memory query costs next to nothing. The trouble starts when the repeat is *inside a loop* or the source is expensive. Watch out especially for `IQueryable` from Entity Framework, where every enumeration is a database round trip, and for queries over `File.ReadLines` or an HTTP stream, which may not even give the same results twice. And once a query runs only once, there's rarely a reason to replace LINQ with hand-written loops; measure before you do.
