### The original: the dashboard asks the domain model

Everything goes through the domain. `OrderBook.Apply` turns each event into a method call on an `Order` (`Ship`, `Refund`), and the order checks its rules. The dashboard holds a reference to the `OrderBook` and, on every refresh, runs one LINQ query:

```csharp
_book.Orders
    .GroupBy(o => o.Customer.Region)
    .Select(g => new RegionTile { Revenue = g.Sum(o => o.Total), Refunded = g.Sum(o => o.Refunded), ... })
```

`Order.Total` is `Lines.Sum(l => l.Amount)`, and `Refunded` sums the refunds. Nothing is stored twice, so nothing can disagree. By the usual rules of good design this is exactly right.

### Count the work

At the default size the replay has **7,000 orders**, **14,217 events** and **356 refreshes**. Every refresh visits every order placed so far, so on average about half of them:

| Per refresh (average) | |
|---|---|
| orders visited | about 3,500 |
| `Order.Total`: lines summed in `decimal` | about 8,800 |
| `Order.Refunded`: a LINQ `Sum` per order, even with no refunds | about 3,500 |
| passes over each region's group (`Sum`, `Sum`, `Count`, `Count`, `Count`) | 5 |

Over the whole replay that's about **1.25 million order visits** and **3 million line amounts** recomputed, to show numbers that changed by at most 40 events since the previous refresh. It allocates about **100 MB**: groupings, iterators and closures for every refresh. The level takes about 210–250 ms here.

### It gets worse every hour

The cost of one refresh is proportional to the orders so far, *n*, and the number of refreshes grows with time too, so the whole week costs **O(r·n·l)**: refreshes × orders × lines. Double the orders and refreshes and the work quadruples. On Monday the dashboard was instant; by Thursday it was the busiest code in the service, and because it runs on the same thread as event processing, it slows orders down too.

### Why the domain model is the wrong shape for this question

The domain model is shaped for **writes**: one order at a time, with its lines and refunds together so a rule like "refund no more than was paid" can be checked. The dashboard asks a **read** question across all orders: totals by region. Answering it from the write model means re-deriving the same aggregate from the full history on every read, even though each event changes only one order.

> **Spot it in code review:** a read path (dashboard, list page, API endpoint) that aggregates over all entities of a type, especially when it's called far more often than the data changes. Ask how many items it walks per call and how often it's called.

Press **Run** to see the timing, then move on to level 2.
