### Eager loading: one query per kind of entity

The domain model is untouched: `Domain.cs` is the same file. What changes is that the use case tells the repository, up front, what it's going to walk:

```csharp
var orders = repository.GetOrdersWithDetailsPlacedBetween(from, to);
```

That method is this report's `Include(o => o.Lines).ThenInclude(l => l.Product)...`. It sends one query per *kind* of entity instead of one per *entity*:

1. the orders in the quarter
2. `OrderLines WHERE OrderId IN (...)` for all of them, grouped into a `Dictionary<int, IReadOnlyList<OrderLine>>`
3. `Customers WHERE Id IN (...)` for every customer id not yet in the identity map
4. `Regions WHERE Id IN (...)`
5. `Products WHERE Id IN (...)`

When the report then reads `order.Lines` or `line.Product`, the lazy getter asks the repository as before, and the repository finds the answer already in memory. **26,962 queries become 5.** The rows sent are exactly the same (97,054), so the whole speedup is round trips saved: from about 300 ms to about 40–60 ms.

### What it costs

- **The use case has to know what it'll touch.** If someone adds `order.Customer.AccountManager` to the report and forgets to load it, lazy loading quietly brings the N+1 back. (Some teams turn lazy loading off entirely, so a forgotten include fails loudly instead of slowing down.)
- **Big `IN` lists.** Real databases cap the parameters per query (about 2,100 in SQL Server). Production code sends ids in chunks of a few hundred: still a handful of queries instead of thousands.
- **Everything is in memory at once.** All 20,000 orders, 70,000 lines and their customers stay alive until the report finishes.

### What's still slow

Look at what we're loading. Every `SELECT *` sends every column: phone numbers, emails, shipping addresses, product descriptions. Each row becomes an `object[]` of boxed values, then an entity, then an identity-map entry, and then the LINQ query walks the object graph and groups 70,000 `(order, line)` pairs by a tuple of strings. That's about 47 MB of allocations to produce 96 totals. The report doesn't want entities at all. It wants six columns per line.
