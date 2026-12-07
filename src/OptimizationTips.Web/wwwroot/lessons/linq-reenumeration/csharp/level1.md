### The original: a query that runs on every iteration

The variable `urgent` *looks* like it holds a sorted list of tickets. It doesn't. LINQ uses **deferred execution**: `Where(...).OrderByDescending(...).ThenBy(...)` just builds an object that remembers *how* to produce the results. Nothing is filtered or sorted until something asks for the items.

And this loop asks over and over:

```csharp
for (int i = 0; i < urgent.Count(); i++)   // runs the query to count the results
{
    var ticket = urgent.ElementAt(i);       // runs the query again to find item i
```

The query isn't a `List`, so `Count()` can't read a stored count, and `ElementAt(i)` can't jump to position `i`. Each call starts from scratch: walk all the tickets, apply the filter, then work through the matches to find the one at position `i` in sorted order.

At the default size, 4,000 tickets with about 1,200 urgent ones:

| | Times the query runs | Filter checks |
|---|---|---|
| `Count()` | ~1,200 | ~4.8 million |
| `ElementAt(i)` | ~1,200 | ~4.8 million, plus re-ordering ~1,200 matches each time |

Producing a 1,200-row page takes millions of operations. Modern .NET is clever enough to avoid a full sort for `ElementAt` on an ordered query, but it still has to re-run the filter and examine every match each time, so the total is **O(n²)**: double the tickets and the time roughly quadruples, or worse.

### Why the tie-breaker?

Several tickets can share the same `LastUpdated` minute. `ThenBy(t => t.Id)` makes their order deterministic, so agents see the same numbering on every refresh, and every level here must produce exactly that order.

> **Spot it in code review:** `Count()`, `ElementAt()`, `Any()` or `Last()` called on a LINQ query (not a `List` or array) inside a loop, or the same query enumerated more than once. Hovering the variable in your IDE and seeing `IEnumerable<T>` or `IOrderedEnumerable<T>` instead of `List<T>` is the clue.

Press **Run** to see the timing, then move on to level 2.
