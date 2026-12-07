### Build an index once, then look things up

The fix is to stop *searching* and start *looking up*. Before the loop, `ToLookup` makes one pass over the orders and files each one under its `CustomerId`, much like a dictionary of lists. Inside the loop, `ordersByCustomer[customer.Id]` is a hash lookup: it jumps straight to that customer's orders without touching anyone else's.

| | Comparisons at 1,000 customers |
|---|---|
| Level 1 | 1,000 × 10,000 = **10,000,000** |
| Level 2 | 10,000 (build) + 1,000 (lookups) ≈ **11,000** |

That's the jump from **O(c × o)** to **O(c + o)**: the work now grows in a straight line with the data. Triple the customers and it takes about three times as long, not nine.

### Why `ToLookup` and not `GroupBy`?

`GroupBy` is *deferred*: nothing happens until you enumerate it, and if you enumerate it inside the loop, you're back to scanning. `ToLookup` runs immediately and gives you an indexable result. It also returns an **empty sequence for a missing key** instead of throwing, so customers with no orders correctly get `0`, with no `ContainsKey` dance.

> This single change is the one that matters. Everything after this is refinement, and in most real code you'd stop here.
