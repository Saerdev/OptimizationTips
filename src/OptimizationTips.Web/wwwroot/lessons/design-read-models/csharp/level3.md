### Running totals: the read model *is* the dashboard

If each event changes one order, it changes one region's totals by a known amount. So instead of storing rows and adding them up on every read, store the totals and apply the difference when the event arrives:

| Event | Update |
|---|---|
| `OrderPlaced` | that region's `Orders++`, `RevenueCents += total` |
| `OrderShipped` | `Shipped++` (waiting = orders − shipped, so no counter needed) |
| `OrderRefunded` | `RefundedCents += amount` |

The read model is now an array of eight `RegionTotals` structs, plus one piece of per-order state: `Dictionary<int, int>` from order id to region, because `OrderShipped` and `OrderRefunded` carry only the order id. A refresh copies eight rows into tiles, in name order worked out once in the constructor. It visits no orders at all: **O(g)** per read, where *g* is the number of regions.

This is the shape event-sourced systems call a **projection**: a fold over the event stream into exactly the state one screen needs. It's also what a materialized view does in a database, or pre-aggregation does with running totals: the work happens once, when the data changes, instead of on every read.

### Where the time goes now

The whole replay takes about 2.3 ms, around **95× faster** than level 1. Reads are now nearly free, so what's left is the write side: the `OrderBook` building `Order` objects, copying lines and checking rules for 14,217 events. The dashboard costs a dictionary lookup and a couple of additions per event. That's the right balance: work proportional to what *happened*, not to how often someone looked.

### What it costs

- **Every tile is code in an event handler.** In level 1 a new number is one more `Sum` or `Count` in the query. Here, you have to work out how each event changes it, which may need new per-order state. The change request in this lesson makes that concrete.
- **Some questions don't fold well.** Totals and counts are easy. A median, "top 10 customers", or "orders older than 3 days still waiting" need more elaborate state (heaps, time buckets) or a different design.
- **Changes to history are expensive.** A new tile starts at zero unless you rebuild the projection by replaying every past event. With an event log that's possible; without one, the new tile only counts from the day it shipped.
- **Ordering and duplicates matter.** In a real system events arrive through a queue. A handler that sees an event twice counts it twice, so production projections track the last event they applied, and make handlers idempotent.
