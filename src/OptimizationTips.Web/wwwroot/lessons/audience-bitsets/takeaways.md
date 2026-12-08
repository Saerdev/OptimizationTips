## Takeaways

- **Set operations build sets.** `Intersect`, `Except`, `Union` and `Distinct` (and `filter` through a `new Set` in JavaScript) hash one whole side every time they run. Inside a loop over campaigns, requests or rows, that's an index rebuilt per query.
- **Build the index once, query it many times.** The segments don't change between campaigns, so their sets shouldn't either. Building all 16 sets once costs about as much as eight campaigns' worth of rebuilding; the other 1,192 campaigns get them for free.
- **Walk the smallest set, probe the others.** An intersection can't be bigger than its smallest input, so that's the only one you need to iterate. With segments from 1% to 60% of users, this alone skips most of the work.
- **Dense, bounded IDs are array indexes.** When IDs run from 1 to roughly the number of users, a `bool[]` (or `Uint8Array`) answers "is user X in this segment?" with one memory read and no hashing.
- **A bitset is that array with one bit per user.** 100,000 users fit in 12.5 KB per segment. AND-ing two segments handles 64 users per instruction (32 in JavaScript), and `BitOperations.PopCount` counts them. The cost per campaign depends on the number of users, not the size of the segments, and it's tiny.
- **Know the build cost.** Every level after the first spends time up front: sets, arrays, bitsets. That pays off because there are 1,200 campaigns over the same 16 segments. One campaign over freshly loaded segments is a different trade-off; measure before building indexes for a single query.

### When *not* to use a bitset

A bitset's size is set by the **largest ID**, not by how many members a segment has. User IDs 1 to 100,000 are perfect. But if your IDs are 64-bit snowflakes, hashes, or database keys that jumped to 2,000,000,000 after a migration, a "bitset" for a 50-user segment would be hundreds of megabytes of zeros. In that case:

- **Sparse and small:** sorted arrays of IDs intersected with a merge (or a hash set, level 2) are the right tool.
- **Huge ID space, but dense in places:** use **roaring bitmaps** (Roaring for .NET, `roaring` for JavaScript, built into Lucene, Elasticsearch, Druid, ClickHouse and others). They split IDs into chunks of 65,536 and store each chunk as a sorted array when it's sparse and as a bitset when it's dense, so you get bitset speed where it helps and small memory where it doesn't.
- **Map IDs to dense positions first.** If the same users are queried over and over, give each one a dense index (0, 1, 2, ...) once, and build the bitsets over those.

And if the data lives in a database, a query with `INTERSECT` or a few `JOIN`s over indexed segment tables may be the simplest answer of all.
