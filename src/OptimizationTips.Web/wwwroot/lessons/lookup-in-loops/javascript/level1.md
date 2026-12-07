### The original: a loop hiding inside a loop

Readable, functional, and the first thing most of us write: *map each customer to the sum of their orders.*

But `orders.filter(...)` doesn't *find* that customer's orders, it **checks every order**, and builds a brand-new array of the matches every time. The array methods hide the inner loop, but it's there:

```js
for (const customer of customers)        // c times...
  for (const order of orders)            // ...o times each
    if (order.customerId === customer.id) total += order.amountCents;
```

At the default size (1,000 customers, 10,000 orders) that's **10 million** callback calls to produce 1,000 numbers, plus 1,000 throwaway arrays for the garbage collector.

### Why it gets worse so fast

The work is *customers × orders*, and both grow together. Switch the size to 3,000 customers: the data triples, the runtime goes up about **9×**.

> **Spot it in code review:** `filter`, `find`, `findIndex`, `some`, `includes` or `indexOf` inside a loop or another array callback, where both collections can grow.
