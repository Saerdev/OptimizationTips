### The original: one query per order, twice

```csharp
foreach (var order in db.OrdersPlacedOn(day))
{
    var customer = db.CustomerById(order.CustomerId);   // a query
    var lines = db.LinesByOrderId(order.Id);            // another query
    ...
}
```

Nothing here looks expensive: two method calls in a loop, each returning a handful of rows. But each call is a **round trip** to the database, and a round trip has a fixed cost that has nothing to do with how many rows come back.

### What one query costs

The harness's `Database` models the parts of that cost that are CPU work (read its comment): the SQL text is formatted and parsed, the query runs, and each result row is copied into a new object. It also has a realistic flaw: `order_lines.order_id` has **no index**, so "the lines of order 530001" means scanning the whole table, about 95,000 rows, to find three of them.

At the default size (1,500 orders on the day):

| | Level 1 |
|---|---|
| Queries | 1 + 1,500 + 1,500 = **3,001** |
| SQL statements parsed | 3,001 |
| Rows examined in `order_lines` | 1,500 scans × ~95,000 = **142 million** |
| Rows actually needed | ~4,500 |

The console shows the count after **Run**: `Queries: 3001`.

### And in production it's worse

This fake leaves out the network. A real round trip to a database in the same data center takes something like 0.2–1 ms of pure waiting, even for a query that finds its row instantly through an index. At 0.5 ms, 3,001 queries is **1.5 seconds** spent waiting before any of the work above, and the database is serving 3,001 requests instead of 3. That's why the DBA noticed this job.

Adding the missing index would fix the scans, and you should add it. But it wouldn't fix the round trips: N+1 is slow even when every query is fast.

> **Spot it in code review:** a query inside a loop over the results of another query. In ORM code, look for navigation properties (`order.Customer`, `order.Lines`) read inside a loop, and in the database or ORM log, look for the same statement repeated with different ids.

Press **Run** to see the timing and the query count, then move on to level 2.
