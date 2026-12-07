### The original: a loop hiding inside a loop

This is the code almost everyone writes first, and it reads beautifully: *for each customer, sum the amounts of the orders that belong to them.*

The catch is that `orders.Where(...)` doesn't *find* that customer's orders, it **checks every order** to see whether it belongs to them. LINQ makes the inner loop invisible, but it's there:

```csharp
foreach (var customer in customers)      // c times...
    foreach (var order in orders)        // ...o times each
        if (order.CustomerId == customer.Id) total += order.Amount;
```

With the default size (1,000 customers, 10,000 orders) that's **10 million** comparisons and delegate calls to produce 1,000 numbers. Each comparison is cheap, but 10 million of anything is not.

### Why it gets worse so fast

The work is *customers × orders*. Both grow together as the business grows, so doubling your customer base roughly **quadruples** the time. Try it: switch the size from 1,000 to 3,000 customers and run again. The data is 3× bigger; the runtime will be about 9× longer.

> **Spot it in code review:** a `Where`, `First`, `FirstOrDefault`, `Any`, `Count(...)` or `List.Contains` inside a `foreach`, where both collections can grow.

Press **Run** to see the timing, then move on to level 2.
