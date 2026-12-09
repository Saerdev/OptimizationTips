### Ask for the whole set, then join in memory

The report needs three sets of rows, and all three can be described by the same condition, "placed on this day":

```sql
SELECT * FROM orders WHERE placed_on = @day ORDER BY id
SELECT DISTINCT c.* FROM customers c JOIN orders o ON o.customer_id = c.id WHERE o.placed_on = @day
SELECT l.* FROM order_lines l JOIN orders o ON o.id = l.order_id WHERE o.placed_on = @day
```

That's **three queries for the whole report**, no matter how many orders there are, and no id lists at all. The database does the join where the data lives: it finds the day's orders through the `placed_on` index, hashes their ids once, and makes one pass over `order_lines`.

Then the code does its own join in memory, with dictionaries:

```csharp
var customers = db.CustomersWithOrdersPlacedOn(day).ToDictionary(c => c.Id);
var totals = new Dictionary<int, (int Lines, long Cents)>(orders.Count);
foreach (var line in lines)
{
    ref var t = ref CollectionsMarshal.GetValueRefOrAddDefault(totals, line.OrderId, out _);
    t.Lines++;
    t.Cents += line.Quantity * line.UnitPriceCents;
}
```

One pass over the lines adds them up per order (`GetValueRefOrAddDefault` updates the entry in place, without a second lookup), and then each order is one lookup for its customer and one for its totals.

| At 1,500 orders | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Queries | 3,001 | 17 | **3** |
| Scans of `order_lines` | 1,500 | 8 | 1 |
| SQL text sent | ~3,000 short statements | 16 long IN lists | 3 short statements |

### What it costs

The queries are more specific to this report: `CustomersWithOrdersPlacedOn` is a join written for one use case, where `CustomerById` could be reused anywhere. In an ORM this is usually a single query with eager loading (`Include(o => o.Customer).Include(o => o.Lines)`) or a projection that selects exactly the report's columns, which is better still: the database could compute the totals with `GROUP BY` and send back 1,500 small rows instead of 4,500 line rows.

Also watch the size of the set. "Everything placed on a day" is bounded; "everything for this customer since 2009" might not be. Set-based queries are the right default for reports and batch jobs, combined with paging when the set can grow without limit.
