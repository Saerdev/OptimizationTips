### Keep it sorted instead of re-sorting

The array is in order before each score arrives, so there's no need to sort it again. Find where the new score belongs and put it there.

JavaScript has no built-in binary search, so we write the classic loop: keep a range `[lo, hi)`, look at the middle, throw away the half that can't contain the answer. About log₂(n) steps, **12** for 4,000 items. `(lo + hi) >>> 1` is a common idiom for "integer midpoint".

```js
sorted.splice(lo, 0, points); // insert at lo, delete nothing
```

`splice` with a delete count of `0` is how you insert into the middle of an array.

| | Work per arrival at 4,000 scores |
|---|---|
| Level 1 | ~4,000 comparator calls + copying the array twice |
| Level 2 | ~12 comparisons + shifting ~2,000 numbers |

### Why it's still O(n²), and still much faster

`splice` must shift every element after the insertion point one slot right, so the stream is still **O(n²)**. But the shift happens inside the engine: no comparator calls, no property reads. Because `sorted` only ever holds small integers, V8 stores it as a packed array of raw numbers (a "SMI" array) and the shift is essentially a memory copy.

That's also why we store `score.points` instead of the score objects: plain numbers are cheaper to compare and move than object references.

Keeping the array ascending means the cutoff is simply `sorted[sorted.length - 10]`.

This is the right tool when you need the **whole** ranking. We don't: we only ever read 10th place.
