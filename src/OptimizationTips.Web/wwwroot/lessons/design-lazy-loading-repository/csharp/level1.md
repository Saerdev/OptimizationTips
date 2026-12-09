### The original: lazy navigation properties

The domain model is textbook. Entities expose relationships as properties, and each property loads on first access:

```csharp
public Customer Customer => _customer ??= _loader.LoadCustomer(CustomerId);
public IReadOnlyList<OrderLine> Lines => _lines ??= _loader.LoadLines(Id);
```

The repository behind `IEntityLoader` maps rows to entities and keeps an identity map per entity type, so a customer with twelve orders is loaded once and shared. The report is one LINQ query over the domain model. Everything is easy to test, and the report never mentions the database.

### Count the queries

The report reads `order.Lines` for every order, and `order.Customer.Region` and `line.Product` for every line. The identity map stops repeats, but every **first** access is a round trip. At the default size (about 20,000 orders in the quarter):

| Navigation | Queries |
|---|---|
| the orders themselves | 1 |
| `order.Lines`, once per order | about 20,000 |
| `order.Customer`, once per distinct customer | about 6,350 |
| `line.Product`, once per distinct product | 600 |
| `customer.Region` | 8 |
| **Total** | **26,962** |

Each query pays the fixed cost (sending the SQL, parsing and planning it, waiting for the reply) before it returns a single row. Here that's about 10 µs, so the round trips alone are around **270 ms** of the roughly 300 ms this level takes. On a real network, where a round trip is 0.2–1 ms, the same report would wait **5 to 27 seconds**. That's the timeout in the ticket.

This is the **N+1 problem**: one query for the list, then one more per item. It's usually spotted as a loop that calls the database. Here there is no such loop in the code: there is a property getter, and the loop is LINQ walking the orders.

### Why the identity map doesn't save it

The identity map is real caching and it helps: without it, customers and products would be loaded once per line, about 100,000 more queries. But it can only remove *repeats*. Lines belong to exactly one order, so every order still needs its own trip, and every customer is still fetched one at a time the first time it shows up.

### What else it does

Every row arrives as an `object[]` of boxed values that is copied into an entity. That's 97,000 rows and about 43 MB of allocations for a report that returns 96 numbers. Keep that in mind: it's the part eager loading won't fix.

> **Spot it in code review:** a navigation property (`order.Customer`, `invoice.Lines`, `user.Roles`) read inside a loop or a LINQ query over a list of entities. Ask what query each first access sends, and how many distinct values the loop will see.

Press **Run** to see the timing and the query count, then move on to level 2.
