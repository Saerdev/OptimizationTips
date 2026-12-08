### Dense IDs: the user ID is the index

A `HashSet<int>` is built for keys that could be anything: 7, -3, 2,000,000,000. Ours can't. User IDs run from 1 to `UserCount`, and every segment draws from that same range. When the keys are **dense and bounded** like that, you don't need hashing at all: make an array with one slot per user and use the ID as the index.

```csharp
var flags = new bool[data.UserCount + 1];   // slot 0 unused, IDs start at 1
foreach (int userId in data.Segments[s].UserIds)
    flags[userId] = true;
```

"Is user 48,213 in this segment?" is now `isMember[s][48213]`: one memory read. No hash function, no buckets, no chains, no comparisons. The walk is the same as level 2 (smallest segment first, stop at the first miss); only the check got cheaper.

| | One membership check | Memory for 16 segments |
|---|---|---|
| Level 2 | hash, find bucket, compare | about 16 bytes per member, 2.6 MB |
| Level 3 | one array read | 1 byte per *user*, 800 KB |

The arrays are also smaller, so more of them stays in the CPU cache while we jump around. The work is the same shape as level 2, plus clearing one array slot per user (*u*) for each segment: **O(u + s + c·m)**, with a much smaller constant.

### Why not sorted arrays?

A classic way to intersect without hashing is to sort each segment once, then walk two sorted lists side by side (merging, or "galloping" ahead in the bigger one). It's a good technique, and the right one when IDs are sparse. Here it came out no faster than level 2: sorting 163,000 IDs costs about as much as building the hash sets, and the comparisons in the merge are hard for the CPU to predict. The dense-ID array skips both.

### What's still wasted

Each flag is a whole byte that stores one bit of information, and we still look at users **one at a time**: about 3,300 per campaign, each with a branch the CPU can't predict. The next level fixes both at once.
