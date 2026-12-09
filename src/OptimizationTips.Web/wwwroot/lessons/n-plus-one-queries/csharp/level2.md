### Batch the lookups: one query per page of ids

If the fixed cost is per query, ask for many rows per query. `WHERE id IN (...)` takes a list of ids, so the loop now works on **pages of 200 orders**:

```csharp
foreach (var page in orders.Chunk(PageSize))
{
    var customerIds = page.Select(o => o.CustomerId).Distinct().ToList();
    var customers = db.CustomersByIds(customerIds).ToDictionary(c => c.Id);
    var linesByOrder = db.LinesByOrderIds(page.Select(o => o.Id).ToList()).ToLookup(l => l.OrderId);
    ...
}
```

Each page costs two queries, whatever its size. The rows come back as one list, so the code indexes them (a `Dictionary` for customers, a `Lookup` for lines) and then builds the page's report rows with lookups instead of queries. `Distinct()` also helps: a customer who ordered twice on the same page is fetched once.

| At 1,500 orders | Level 1 | Level 2 |
|---|---|---|
| Queries | 3,001 | 1 + 8 pages × 2 = **17** |
| Scans of `order_lines` | 1,500 | 8 |
| Rows examined in `order_lines` | ~142 million | ~760,000 |
| Network waiting at 0.5 ms per query | ~1.5 s | ~9 ms |

The scan still happens (the index is still missing), but now each scan finds the lines of 200 orders at once, by checking each row's `order_id` against a hash set of the requested ids.

### Why pages, and not one giant IN list?

Databases limit the number of parameters in one statement (SQL Server allows 2,100; this fake enforces the same). A long `IN` list is also a long statement to send, parse and plan, and some databases plan it badly. Pages of a few hundred are a safe, common default, and the number of queries still drops by a factor of 100 or more.

This is the shape you get from most ORMs' "batch loading" or "split query" features, and from GraphQL's DataLoader: collect the ids, send one query, hand the results back.

### What's left

17 queries is fine, but notice that we're asking the database for rows by ids *it just gave us*. The database already knows which orders were placed on the day. Level 3 asks it directly.
