### A read query shaped like the report

Entities exist to protect rules when data *changes*: an order can't be shipped twice, a line can't have a negative quantity. A report changes nothing. So the report stops going through the domain model and gets its own read-side query object, `SalesQueries`:

```sql
SELECT o.Id, r.Name, p.Category, l.Quantity, l.UnitPriceCents, l.DiscountCents
FROM OrderLines l
JOIN Orders o ON ... JOIN Customers c ON ... JOIN Regions r ON ... JOIN Products p ON ...
WHERE o.PlacedAt >= @from AND o.PlacedAt < @to
ORDER BY o.Id
```

(The harness's `SelectSalesLines` stands for that query. In a real codebase it would be SQL in a query class, run with Dapper, or an EF query that projects into a DTO with `Select` instead of loading entities.)

The structure is now split in two:

- **Write side**: `OrderRepository` and the entities, unchanged, used by the screens that create and edit orders.
- **Read side**: `SalesQueries`, which returns exactly what one screen needs and is never used to change anything. This split is the "Q" in **CQRS** (command/query responsibility segregation), and you don't need separate databases to do it: separate code paths are enough.

### Why it's faster

| | Level 2 | Level 3 |
|---|---|---|
| Queries | 5 | 1 |
| Rows sent | 97,054 (orders, lines, customers, products, regions) | 70,093 (one per line) |
| Columns per row | 3–7, every column | 6, only the needed ones |
| Objects built | entities, identity maps, line lists, LINQ groups | one small `Totals` struct per (region, category) |
| Allocated | about 47 MB | about 14 MB, nearly all of it the driver's rows |

The joins happen in the database, which is what databases are built for: they follow indexes and don't materialize objects. Each row is read once, straight into a `Totals` struct in a `Dictionary` (updated in place with `CollectionsMarshal.GetValueRefOrAddDefault`). Because the rows come back ordered by order id, "how many distinct orders" is a comparison with the last order id seen, not a `Distinct()`.

The report now takes about 8 ms, around **35–50× faster** than level 1 (it varies with machine load). On a real network, where level 1's 26,962 round trips would cost many seconds, the gap is far bigger.

### What it costs

- **SQL is back.** The query duplicates knowledge the domain model already had (how orders relate to regions). When the schema changes the read queries change too, and only an integration test against a real database catches a mistake in them.
- **No domain logic on the read side.** The line amount is computed again here instead of by `OrderLine.AmountCents`. If a rule like "discounts never exceed the line total" lived in the entity, the read query has to repeat it or the two will disagree.
- **One query per screen.** Each read query is cheap, but a codebase with 200 screens has 200 of them to keep correct.
