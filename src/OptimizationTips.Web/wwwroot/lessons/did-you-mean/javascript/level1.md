### The original: a full table for every pair

This is the edit-distance algorithm as it appears in every textbook, and the selection reads like the spec: score every term, keep the ones within 2, sort by distance then name, take the first.

### How the table works

`d[i][j]` is the edit distance between the first `i` letters of the query and the first `j` letters of the term. Row 0 and column 0 are easy (turning nothing into `j` letters takes `j` insertions). Every other cell looks at three neighbours:

```js
d[i][j] = Math.min(
  d[i - 1][j] + 1,        // delete the query's letter
  d[i][j - 1] + 1,        // insert the term's letter
  d[i - 1][j - 1] + cost, // keep it (cost 0) or replace it (cost 1)
);
```

Here's the full table for `cat` → `cart`. The answer is the bottom-right cell: 1 edit (insert the `r`).

| | | c | a | r | t |
|---|---|---|---|---|---|
| | 0 | 1 | 2 | 3 | 4 |
| **c** | 1 | 0 | 1 | 2 | 3 |
| **a** | 2 | 1 | 0 | 1 | 2 |
| **t** | 3 | 2 | 1 | 1 | **1** |

It's correct, and for a single pair of words it's fast. The trouble is how many pairs there are, and what each one costs.

### What one search costs

At the default size the batch is 100 queries × 80,000 terms = **8,000,000 pairs**. The terms average about 10 letters, so each table has about 120 cells:

8,000,000 pairs × ~120 cells ≈ **980 million** cell calculations

And every pair also:

- **allocates a new table**: an outer array plus one `new Array(...).fill(0)` per row, about 12 arrays per pair. That's roughly **100 million short-lived arrays** per batch for the garbage collector to clean up.
- **follows two pointers per cell read** (`d[i - 1]`, then `[j]`), into arrays scattered around the heap.
- **creates a `{ term, distance }` object** in `map`, for every term, and `map` and `filter` build two 80,000-element arrays per query, almost all of which is thrown away.

The `sort` itself is cheap here: only a handful of terms survive the `filter`. The cost is everything that happens before it, for every term. That's **O(q·n·a·b)**: q queries × n terms × an a-by-b table for every pair.

A note on the comparator: it uses `<` and `>`, which compare strings by UTF-16 code unit, the same order as C#'s ordinal comparison. `localeCompare` would be slower and can order some strings differently depending on the user's locale.

### The real waste

The question for each term is "is it within 2 edits, and does it beat the best so far?" Almost always the answer is no, and it's obvious early: `headphnoes` and `fleaxmock` only have a few letters in common. Level 1 still fills in every cell to compute an exact answer like 8, when all we needed to know was "more than 2".

> **Spot it in code review:** an allocation (`new Array`, `map`, `filter`, an object literal, a closure) inside the innermost loop of a nested loop. Multiply the number of iterations by what each one allocates; if that's millions of objects, it will show up in the timings.

Press **Run** to see the timing, then move on to level 2.
