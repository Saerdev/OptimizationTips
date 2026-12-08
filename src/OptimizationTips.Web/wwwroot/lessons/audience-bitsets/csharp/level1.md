### The original: Intersect() the lists, for every campaign

For each campaign, start with the first segment's user IDs and `Intersect` them with each of the other segments, then `Count()` what's left. It's exactly the definition of an audience, LINQ makes it two lines, and `Intersect` even handles duplicates for us. Nothing here looks expensive.

### What Intersect does behind the scenes

`first.Intersect(second)` can't know whether an ID is in `second` without searching it, so the first time you enumerate it, it:

1. **Builds a brand-new `HashSet<int>`** from every ID in `second`: hashing each one, filling buckets, growing the table as it goes.
2. Walks `first` and keeps each ID it finds in that set.

Chaining a third segment builds a third set and walks the result of the second step. Then the loop moves on to the next campaign and does it all again, **from scratch**, even when that campaign uses the same segments. Nothing is shared between campaigns: every set is built, used once, and thrown away for the GC.

### Adding it up

At the default size, a campaign ANDs 3 segments on average, and the segments it builds sets for hold about 20,000 users between them. Across 1,200 campaigns that's:

- **24 million** hash-set inserts (about 16 bytes each, so roughly 390 MB of sets allocated and thrown away), and
- **14 million** lookups as the first list is walked,

for 16 segments that never change. And it walks whichever segment happens to be listed *first*. If that's "Has the mobile app" (60% of users), it checks 30,000 IDs even when the next segment is "Beta tester" with 500. With *c* campaigns and *s* user IDs across all the segment lists, every campaign hashes its own share of *s* again: **O(c·s)**, with a big constant for the hashing.

> **Spot it in code review:** `Intersect`, `Except`, `Union`, `Distinct`, `ToHashSet()` or `Contains` on a list, inside a loop, over data that doesn't change between iterations.

Press **Run** to see the timing, then move on to level 2.
