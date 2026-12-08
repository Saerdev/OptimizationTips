### Only the band near the diagonal, and stop early

We never need the exact distance of a bad term, only "is it at most `limit`?". That smaller question lets us skip most of the table, using two facts about it.

### Fact 1: far from the diagonal, every cell is too big

Cell `(i, j)` compares `i` letters with `j` letters, so it's at least `|i - j|` (the length difference again). With a limit of 2, any cell more than 2 columns away from the diagonal is already over the limit, and so is anything built from it. So each row only fills in the **band** from column `i - limit` to `i + limit`: at most 5 cells, however long the words are. Here's `cat` → `cart` with a limit of 1 (`·` cells are never computed):

| | | c | a | r | t |
|---|---|---|---|---|---|
| | 0 | 1 | · | · | · |
| **c** | 1 | 0 | 1 | · | · |
| **a** | · | 1 | 0 | 1 | · |
| **t** | · | · | 1 | 1 | **1** |

The cell just outside each side of the band is set to `tooFar` (`limit + 1`), so the formula can read it like any other neighbour and it can never win the `Math.min`. The rows are 2 longer than the longest term so the right-hand sentinel always fits. (A write past the end of a typed array is silently ignored, so getting this size wrong wouldn't throw; it would just give wrong answers.)

That alone turns the work per pair from **O(a·b)** into **O(k·a)**, where k is the limit, and the whole search from O(q·n·a·b) into **O(q·n·k·a)**.

### Fact 2: once a whole row is too big, give up (Ukkonen's cut-off)

Moving down or right through the table, the numbers never get smaller: every step either keeps a letter (+0) or makes an edit (+1). Any path to the bottom-right corner passes through every row. So if **every** cell in the band of row `i` is already over the limit, the final answer must be too, and we return `tooFar` right there.

For a term that looks nothing like the query, that happens after two or three rows. On average a pair is finished after **3.3 rows**, about 13 cells instead of 110.

### Shrink the limit as you go

The limit starts at 2. As soon as we find a term at distance 1, a distance-2 term can't win any more, so the limit becomes 1: a narrower band, a tighter length check, and earlier exits for every term after it. Find an exact match and the limit drops to 0.

Note the limit becomes the best distance, **not** one less. A later term at the *same* distance can still win if it sorts first, so it has to be scored.

| | Pairs scored | Cells filled |
|---|---|---|
| Level 1 | 8,000,000 | ≈ 980,000,000 |
| Level 2 | ≈ 3,700,000 | ≈ 414,000,000 |
| Level 3 | ≈ 3,400,000 | ≈ 44,000,000 |

### What it still costs

The table is now cheap, but we still *start* one for about 3,400,000 pairs: set up row 0, compute two or three rows, bail out. Most of those terms could have been rejected without touching the table at all.
