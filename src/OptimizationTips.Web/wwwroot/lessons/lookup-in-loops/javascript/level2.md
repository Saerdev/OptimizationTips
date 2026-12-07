### Build an index once, then look things up

`Map.groupBy` (available in every current browser and Node 21+) makes **one** pass over the orders and files each one under its `customerId`. Inside the loop, `ordersByCustomer.get(customer.id)` is a hash lookup that jumps straight to that customer's orders.

| | Callback calls at 1,000 customers |
|---|---|
| Level 1 | 1,000 × 10,000 = **10,000,000** |
| Level 2 | 10,000 (group) + 10,000 (sums) ≈ **20,000** |

That's **O(c × o) → O(c + o)**. Triple the data and it takes about three times as long, not nine.

Two details matter:

- **Use a `Map`, not a plain object, for lookups by id.** Object keys are always strings, so every numeric id would be converted to a string on each access. A `Map` keeps keys as they are and is built for frequent additions.
- **Missing keys return `undefined`.** A customer with no orders isn't in the map, hence the `?? []`.

> This is the change that matters. In most production code you'd stop here.
