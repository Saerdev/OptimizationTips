### Loop backwards and remove by index

If you already know *where* the item is, you don't need `Remove` to search for it. `RemoveAt(i)` skips straight to the shift.

The trouble with removing by index in a forward loop is that everything after `i` slides left, so the next item lands on index `i` and the loop's `i++` skips it. Walking **backwards** avoids that: removing `orders[i]` only moves items at higher indexes, which you've already checked. The indexes still ahead of you (lower ones) don't change. No copy of the list is needed either.

| | At 20,000 orders |
|---|---|
| Level 1 | ~37 million `Equals` calls + ~50 million items shifted |
| Level 2 | 0 comparisons + ~37 million items shifted |

### Why this is so much faster here

Both versions still shift, but the shift is cheap per item: `RemoveAt` hands the whole move to `Array.Copy`, which is a block memory copy, the kind of work CPUs are extremely good at. The search in level 1 was a method call and a comparison *per item*. Dropping it removes most of the cost.

### Still O(n²)

Don't let the speedup fool you: each removal still moves on average thousands of items, so the work still grows with the **square** of the list size. Try the 40,000 size and you'll see the time roughly quadruple again. It's a better constant on the same curve, and when the list is big enough it will hurt again.

> Iterating backwards is a classic trick worth knowing, for removing by index from any array-backed list. But the real fix is to stop removing items one at a time.
