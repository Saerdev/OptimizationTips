### Loop backwards and splice by index

If you already know *where* the element is, there's nothing to search for: `splice(i, 1)` can go straight to the shift.

Looping **backwards** is what makes removing by index safe. Splicing `orders[i]` only moves elements at higher indexes, which you've already checked; the lower indexes still ahead of you don't change, so nothing is skipped. It also drops the `[...orders]` copy.

| | At 20,000 orders |
|---|---|
| Level 1 | ~50 million comparisons + tens of millions of moves |
| Level 2 | 0 comparisons + tens of millions of moves |

### Why it's faster, and why not by more

The shift is now the whole cost. V8 stores an array of objects as one contiguous block of pointers, and `splice` moves that block with something close to a `memmove`, which is about the cheapest thing a CPU can do per element. Removing the `indexOf` scan removes the other half of the work, so expect a few times faster.

### Still O(n²)

Each removal still moves, on average, thousands of elements, so the work still grows with the **square** of the array size. Double the orders and the time roughly quadruples, just like level 1. It's a better constant on the same curve.

### Engines make this unpredictable, too

V8 has fast paths for `splice` (for instance, when the gap is near the front it can move the *start* of the array instead of the elements after it), and they work well for arrays of moderate size. Push the array much past a few tens of thousands of elements and, depending on where it lives in memory and what the garbage collector is doing, the same loop can suddenly get many times slower. That's why this lesson tops out at 20,000 orders. Code whose speed depends on engine heuristics is fragile; level 3 doesn't depend on any.

> Iterating backwards is a classic trick for removing by index, worth knowing in any language. But the real fix is to stop removing elements one at a time.
