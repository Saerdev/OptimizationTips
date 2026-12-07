### Compact in place with a write pointer

Instead of removing elements one by one, move the ones you **keep** to where they belong, then cut off what's left. Two positions walk through the same array:

- `read` visits every element once.
- `write` marks where the next kept element goes. Each kept order is written **at most once**, straight to its final slot, instead of shuffling one slot left for every cancelled order before it.

When the loop ends, the first `write` elements are exactly the orders to keep, in their original order. `orders.length = write` truncates the array in one step.

At 20,000 orders that's 20,000 reads and about 15,000 writes, against roughly a hundred million operations in level 1. It's **O(n)**: double the array, double the time.

### What about `filter`?

```js
const kept = orders.filter((o) => !o.isCancelled);
```

is also O(n), shorter, and the idiomatic choice **when you don't need to change the array in place**. The difference is that it allocates a brand-new array: fine in most code, but not what this ticket needs, because the export code holds a reference to the original array. (You'd have to copy the results back, at which point the loop above is simpler.)

### Engine notes

- This loop only reads and writes elements of a dense array, which V8 compiles to plain memory accesses. Avoid `delete orders[i]` as a "quick" removal: it leaves a hole, which switches the array to a slower holey representation and doesn't shrink it.
- Setting `length` to a smaller value is the standard way to truncate; the engine frees the tail in one go.
