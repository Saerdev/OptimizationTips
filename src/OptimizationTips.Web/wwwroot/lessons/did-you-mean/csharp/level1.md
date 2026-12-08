### The original: a full table for every pair

This is the edit-distance algorithm as it appears in every textbook, and the selection reads like the spec: score every term, keep the ones within 2, order by distance then name, take the first.

### How the table works

`d[i, j]` is the edit distance between the first `i` letters of the query and the first `j` letters of the term. Row 0 and column 0 are easy (turning nothing into `j` letters takes `j` insertions). Every other cell looks at three neighbours:

```csharp
d[i, j] = Math.Min(Math.Min(
    d[i - 1, j] + 1,           // delete the query's letter
    d[i, j - 1] + 1),          // insert the term's letter
    d[i - 1, j - 1] + cost);   // keep it (cost 0) or replace it (cost 1)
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

At the default size the batch is 100 queries × 10,000 terms = **1,000,000 pairs**. The terms average about 9 letters, so each table has about 105 cells:

1,000,000 pairs × ~105 cells ≈ **104 million** cell calculations

And every pair also:

- **allocates a new `int[a + 1, b + 1]`**, about 450 bytes. That's about **450 MB of garbage** per batch, all of it dead a microsecond later, and the garbage collector has to keep up.
- **indexes a 2D array**, which costs a multiply and two bounds checks per access (four accesses per cell).
- **allocates an anonymous object** and makes two delegate calls in the LINQ pipeline, for a term that's thrown away by `Where` more than 99.9% of the time.

The `OrderBy` itself is cheap here: only a handful of terms survive the `Where`. The cost is everything that happens before it, for every term. That's **O(q·n·a·b)**: q queries × n terms × an a-by-b table for every pair.

### The real waste

The question for each term is "is it within 2 edits, and does it beat the best so far?" Almost always the answer is no, and it's obvious early: `headphnoes` and `fleaxmock` only have a few letters in common. Level 1 still fills in every cell to compute an exact answer like 8, when all we needed to know was "more than 2".

> **Spot it in code review:** an allocation (`new`, `ToList`, a closure, an anonymous object) inside the innermost loop of a nested loop. Multiply the number of iterations by the size of the allocation; if that's more than a few megabytes, it will show up in the timings.

Press **Run** to see the timing, then move on to level 2.
