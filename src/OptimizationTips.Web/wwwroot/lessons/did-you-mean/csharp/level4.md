### Group by length, and rule most terms out without the table

Two changes, both about **not starting** the table for terms that can't win.

### 1. Visit the terms by length, closest length first

One counting-sort pass groups the terms by length into `byLength`, with `start[n]` marking where the length-`n` terms begin. Then each query visits its own length first, then one longer and one shorter, then two.

Most typos keep the length or change it by one, so the best match usually turns up in the first group or two. That shrinks the limit early, and once the best distance is 1, the whole "two letters longer/shorter" groups are skipped without looking at a single term. The tie-break is by name, not by position, so the visiting order can't change the answer.

On its own this is a modest win. The bigger one is next.

### 2. A one-instruction lower bound: which letters does the word use?

Give every word a 32-bit mask with one bit per letter it contains (`1 << (c & 31)` puts `a` to `z` in bits 1 to 26). Now think about what one edit can do to that **set of letters**:

- an insertion can add at most one letter to the set,
- a deletion can remove at most one,
- a replacement can remove one and add one.

So each edit changes at most **2 bits**, which means *bits that differ ≤ 2 × distance*. Turn that around: if `PopCount(termMask ^ queryMask) > 2 * limit`, the distance must be over the limit, and the term is out.

`BitOperations.PopCount` is a single CPU instruction. The masks for the catalog are computed once per call, in the same pass that groups by length.

It's a **lower bound**, so it's never wrong: it can let a hopeless term through (anagrams have identical masks), but it can never reject a term that would have qualified. And it's a very good filter on real words: of the 342,000 terms the length groups let through, only about **8,600 (2.5%)** survive the mask check and get a table.

| | Tables started | Cells filled |
|---|---|---|
| Level 1 | 1,000,000 | ≈ 104,000,000 |
| Level 2 | 409,000 | ≈ 38,000,000 |
| Level 3 | 373,000 | ≈ 4,800,000 |
| Level 4 | 8,600 | ≈ 142,000 |

The banded table is level 3's, unchanged. Level 4 just calls it over 40 times less often. Every term still costs a mask check, so the whole search is **O(q·n + q·m·k·a)**, where m is the number of terms that survive the cheap checks: under a hundred per query instead of thousands.

### Know when this isn't enough

This is still a loop over the catalog for every query: **O(n)** per search, with a very small constant. That's fine at 10,000 terms, and still well under a millisecond per search at ten times that. At millions of terms, or thousands of searches per second, you want an index built once that only ever looks at plausible candidates:

- **BK-tree:** a tree keyed by edit distance; the triangle inequality lets a search skip whole subtrees.
- **SymSpell:** precompute every "term with up to 2 letters deleted" into a hash table, then look up the query's deletions. Extremely fast lookups, at the cost of a big index.
- **Trigram index:** index terms by their 3-letter chunks, only score terms sharing enough trigrams with the query. This is what Postgres's `pg_trgm` and most search engines' fuzzy matching do.
