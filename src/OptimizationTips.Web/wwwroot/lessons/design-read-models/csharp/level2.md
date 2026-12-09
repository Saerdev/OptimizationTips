### A read table: one small row per order

The structure changes in one important way: the dashboard no longer reads the domain model. It has its own **read model**, and `ShopService` hands it every event right after the domain has accepted it:

```csharp
book.Apply(e);        // the domain checks the rules
dashboard.When(e);    // the read model records what happened
```

The read model is a `List<OrderRow>`, one 32-byte struct per order with only what the tiles need: a region index, the total in cents, the refunded cents, and a shipped flag. Each event updates one row:

- `OrderPlaced` computes the total once, from the event's lines, and appends a row.
- `OrderShipped` sets the flag; `OrderRefunded` adds to the refunded cents. A `Dictionary<int, int>` maps an order id to its row.

A refresh is still a scan, but a very different one: one tight loop over contiguous structs, adding into four small arrays indexed by region. No `GroupBy`, no lambdas, no `decimal` (money is whole cents until the tile is built), no recomputing line totals.

| | Level 1 | Level 2 |
|---|---|---|
| Per refresh | walk ~3,500 order objects, ~8,800 lines, 5 passes per group | one loop over ~3,500 structs |
| Order totals computed | once per order *per refresh* | once per order, ever |
| Allocated over the replay | about 100 MB | about 4.5 MB |
| Time | about 220 ms | about 4–4.5 ms |

That's around **50× faster**, and the domain model didn't change at all: `Domain.cs` is the same file.

### What it costs

There are now two copies of every order's total: one derived by `Order.Total`, one stored in the row. They agree only because every event goes through both, in the same order. If someone changes an order without an event, or a handler has a bug, the dashboard will be wrong and nothing will say so. Teams that run projections in production keep a way to **rebuild** one by replaying the event history, for exactly this reason.

### What's still slow

Every refresh still visits every order so far. That's O(n) per read, and reads still outnumber the changes that matter. Most of what each scan adds up hasn't changed since the last refresh: at most 40 rows have.
