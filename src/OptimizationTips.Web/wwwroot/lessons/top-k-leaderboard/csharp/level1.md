### The original: re-rank everyone, every time

The code says exactly what we mean: *add the score, rank the leaderboard, read 10th place.* The problem is that "rank the leaderboard" is a full sort, and it runs once **per arrival**.

Look at what one iteration does when 1,000 scores have arrived:

- `OrderByDescending` copies 1,000 keys into a buffer and sorts them: roughly 1,000 × log₂(1,000) ≈ **10,000 comparisons**.
- `ToList()` allocates a brand-new 1,000-element list. The old one becomes garbage.
- All of that to read **one** number.

Then the next score arrives and it all happens again with 1,001 elements. The list was already sorted a moment ago, and only one element is out of place, but `OrderBy` doesn't know or care; it sorts from scratch.

### Adding it up

At the default size (2,000 scores) the sorts add up to roughly **20 million comparisons**, plus 2,000 throwaway lists holding about 2 million element copies between them. The cost of each arrival grows with the size of the list, so the whole stream is **O(n² log n)**. Switch the size to 4,000 scores: that's twice the data, and the runtime goes up by more than 4×.

That growing per-arrival cost is what the ticket describes: the service gets slower as the tournament goes on, even though the scores arrive at the same rate.

> **Spot it in code review:** `OrderBy`, `Sort`, `Max`/`Min` or `ToList()` of the whole collection inside a loop that also adds to that collection.

Press **Run** to see the timing, then move on to level 2.
