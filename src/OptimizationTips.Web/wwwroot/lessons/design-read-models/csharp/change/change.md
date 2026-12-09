### Change request: a refund-rate tile per region

> **OPS-417:** The returns team wants to see, per region, what share of shipped orders ended up refunded. Show it as a percentage with one decimal, next to the refunded amount.

The harness now has a new property on `RegionTile`:

```csharp
// the share of the region's shipped orders that got at least one refund, in percent
public decimal RefundRatePercent { get; init; }
```

computed as `Shipped == 0 ? 0 : Math.Round(100m * refundedOrders / Shipped, 1)`. An order refunded twice (a partial refund, then the rest) counts **once**. Both designs must show exactly the same numbers. Implement it in both, then compare what you had to touch.

### In the domain-model design (level 1)

Everything you need is already in the domain model: an order knows its refunds. The change is two lines in `SalesDashboard.Read`:

```csharp
int refundedOrders = g.Count(o => o.Refunds.Count > 0);
...
RefundRatePercent = shipped == 0 ? 0 : Math.Round(100m * refundedOrders / shipped, 1),
```

No new state, no event handling, and the number is correct for every order ever placed, the moment it deploys. It also makes every refresh do one more pass over every order, so the design that was already slow gets a little slower (about 220 ms here).

### In the projection design (level 3)

The running totals don't know which orders were refunded, so the tile needs new state and new handler code:

1. A new counter, `RefundedOrders`, in `RegionTotals`.
2. New **per-order** state: a `HashSet<int>` of orders that have been refunded at least once. Without it, an order's second refund would count it twice, and the rate would be wrong only for orders with partial refunds, which is exactly the kind of bug that survives testing.
3. The `OrderRefunded` handler updates both: `if (_refundedOrders.Add(r.OrderId)) t.RefundedOrders++;`
4. The tile builder computes the rate from the counters.

The read path stays O(regions) and the whole replay still takes about 2.2 ms, about **100× faster** than the domain-model version with the same tile.

### What to notice

- **Where the knowledge lives.** In level 1 the question is answered from facts the model already keeps. In level 3 you had to decide what each event means for the new number, and spot the double-refund edge case yourself.
- **History.** Here the projection is rebuilt from the start of the replay on every run, so the new counter is right. In production, a projection that has been running since March only starts counting refunds from the moment the new code deploys. To show the right rate you have to **replay** the event history into a fresh copy of the projection (or backfill from the source tables) and switch over. Plan for that whenever you add a field to a read model.
- **Testing.** The level-1 change is covered by any test that checks the tile. The level-3 change needs tests for each event that affects it, including the sequence "partial refund, then the rest".

That's the trade in one change request: the projection made every refresh nearly free and made every new question cost real design work.
