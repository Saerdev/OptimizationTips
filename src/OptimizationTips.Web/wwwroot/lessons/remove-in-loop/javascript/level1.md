### The original: a search and a shift for every removal

Splicing out of the array you're iterating is a well-known bug: after `splice(i, 1)` the next element slides into index `i`, and the loop moves on to `i + 1`, skipping it. So the common fix is to iterate over a copy (`[...orders]`) and remove from the original. It's correct, and it reads well.

The cost hides in the two calls inside the `if`:

1. **`orders.indexOf(order)`** walks the array from index 0, comparing with `===` until it finds the order.
2. **`orders.splice(index, 1)`** closes the gap by moving every element after it one slot to the left (and allocates a one-element array of removed items that you throw away).

Between them they touch nearly the whole array, on *every* removal:

```js
for (const order of copy) {                       // n times...
  if (!order.isCancelled) continue;
  let i = 0;
  while (orders[i] !== order) i++;                // search: walk up to it
  for (let j = i; j < orders.length - 1; j++)     // shift: move the rest left
    orders[j] = orders[j + 1];
  orders.length--;
}
```

At the default size (20,000 orders, about 5,000 cancelled) that's roughly **50 million** comparisons plus tens of millions of element moves, to throw away 5,000 orders. Engines run `indexOf` and the shift inside `splice` as tight native loops, which is the only reason this finishes as quickly as it does.

### Why it gets worse so fast

Double the orders and you double both the number of removals and the length of each search and shift: roughly **4×** the time. Compare the 10,000 and 20,000 sizes.

> **Spot it in code review:** `splice`, `indexOf`, `findIndex` or `shift`/`unshift` inside a loop over the same array (or a copy of it), when the array can be large.

Press **Run** to see the timing, then move on to level 2.
