### Skip by length, reuse two Int32Array rows, keep the best in a loop

Three independent fixes, none of which changes the algorithm.

**1. Rule terms out by length.** Every edit changes the length by at most one, so the distance is at least the difference in length. If `Math.abs(term.length - query.length) > 2`, the term can't qualify and we skip it without building anything. The catalog's lengths run from 4 to 14, so this skips well over half the pairs: about **3,700,000** of 8,000,000 are left.

**2. Two rows instead of a matrix.** Look at the formula again: row `i` only reads row `i - 1` and itself. Once a row is finished, the one above it is never needed again. So keep two rows, `previous` and `current`, fill `current` from `previous`, then swap them. They're allocated once, sized for the longest term, and reused for every pair: **zero allocations per pair**.

They're `Int32Array`s: one contiguous block of 32-bit integers, so reading `previous[j]` is a single memory access instead of two pointer hops. Letters are compared with `charCodeAt`, which returns a number, instead of `a[i - 1]`, which makes a one-letter string.

**3. Track the best in the loop.** No object per term, no `map`, `filter` or `sort`. Two variables, `bestTerm` and `bestDistance`, and one comparison:

```js
if (distance < bestDistance || (distance === bestDistance && term < bestTerm))
```

`term < bestTerm` is the same order the level 1 comparator used, so the tie-break picks the same term.

| | Pairs scored | Cells filled | Allocated |
|---|---|---|---|
| Level 1 | 8,000,000 | ≈ 980,000,000 | ≈ 100 million arrays + 8 million objects |
| Level 2 | ≈ 3,700,000 | ≈ 414,000,000 | 2 typed arrays |

### What's still wasted

The surviving pairs still fill in their **whole** table. A term the same length as the query but with completely different letters gets all ~110 cells computed, to produce an exact distance of 7 or 8 that we immediately throw away because it's over 2. We're answering a much harder question than we're asking. Level 3 asks the easy one.
