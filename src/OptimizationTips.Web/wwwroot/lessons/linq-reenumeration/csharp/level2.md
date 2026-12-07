### A half fix: ToList() in the wrong place

Someone reads that "LINQ queries re-run unless you call `ToList()`" and adds one. It's a common move, and here it lands after the `Where`:

```csharp
List<Ticket> open = tickets.Where(...).ToList();               // runs once, stored
var urgent = open.OrderByDescending(...).ThenBy(...);          // still a recipe
```

`ToList()` only materializes *what comes before it*. The filter now runs once, and `urgent.Count()` becomes cheap: LINQ can see the source is a `List` and that sorting doesn't change the count. But `OrderByDescending(...).ThenBy(...)` after it is a brand-new deferred query, and `ElementAt(i)` still re-runs it on every iteration: copy the ~1,200 matches, extract their keys, and work through them to find position `i`.

| | Per iteration at 4,000 tickets |
|---|---|
| Level 1 | filter 4,000 tickets twice, then order ~1,200 matches |
| Level 2 | order ~1,200 matches |

That's a real improvement, roughly half the work or better, and it gets relatively bigger as the share of filtered-out tickets grows. But the loop still repeats an O(n) step n times, so the method is still **O(n²)**: double the tickets and the time still roughly quadruples. Try the largest size.

### The rule to remember

A LINQ query is only materialized up to the point where you call `ToList()`, `ToArray()`, `ToDictionary()` and the like. Any `Where`, `OrderBy` or `Select` you chain *after* that point is deferred again. Put the `ToList()` at the very end of the query, right where you need the finished results.

> A quick check: hover the variable you loop over. If your IDE says `IEnumerable<T>` or `IOrderedEnumerable<T>`, it's a query. If it says `List<T>` or `T[]`, it's data.
