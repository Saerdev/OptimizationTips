### Skip by length, reuse two rows, keep the best in a loop

Three independent fixes, none of which changes the algorithm.

**1. Rule terms out by length.** Every edit changes the length by at most one, so the distance is at least the difference in length. If `|term.Length - query.Length| > 2`, the term can't qualify and we skip it without building anything. The catalog's lengths run from 4 to 14, so this skips well over half the pairs: **409,000** of 1,000,000 are left.

**2. Two rows instead of a matrix.** Look at the formula again: row `i` only reads row `i - 1` and itself. Once a row is finished, the one above it is never needed again. So keep two `int[]` rows, `previous` and `current`, fill `current` from `previous`, then swap them. They're allocated once, sized for the longest term, and reused for all 1,000,000 pairs. That's **zero allocations per pair** instead of 450 bytes, and plain 1D array indexing instead of the 2D multiply.

**3. Track the best in the loop.** No anonymous object per term, no delegates, no `OrderBy`. Two variables, `bestTerm` and `bestDistance`, and one comparison:

```csharp
if (distance < bestDistance ||
    (distance == bestDistance && string.CompareOrdinal(term, bestTerm) < 0))
```

`string.CompareOrdinal` is the same order as `StringComparer.Ordinal` in level 1, so the tie-break picks the same term.

| | Pairs scored | Cells filled | Allocated |
|---|---|---|---|
| Level 1 | 1,000,000 | ≈ 104,000,000 | ≈ 450 MB |
| Level 2 | 409,000 | ≈ 38,000,000 | 2 small arrays |

### What's still wasted

The surviving pairs still fill in their **whole** table. A term the same length as the query but with completely different letters gets all ~90 cells computed, to produce an exact distance of 7 or 8 that we immediately throw away because it's over 2. We're answering a much harder question than we're asking. Level 3 asks the easy one.
