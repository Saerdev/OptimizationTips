### Build each segment's set once, and walk the smallest

Two changes, both about not repeating work.

**1. Build the sets once.** The 16 segments are the same for every campaign, so build one `HashSet<int>` per segment *before* the loop, and let every campaign share them. That's about 163,000 inserts in total, roughly what level 1 spends on its first eight campaigns. The other 1,192 campaigns get their sets for free.

**2. Walk the smallest segment.** An audience can never be bigger than its smallest segment: if you're not a beta tester, you're not in "beta testers in the EU with the app", whatever else is true about you. So sort the campaign's sets by `Count`, walk only the smallest one, and check each user against the others with `Contains`. The `break` stops at the first segment the user is missing from, so most users cost a single lookup.

| | Work at 50,000 users, 1,200 campaigns |
|---|---|
| Level 1 | **24,000,000** inserts into throwaway sets + 14,000,000 lookups |
| Level 2 | 163,000 inserts, once + **3,900,000** users walked, 1 to 3 lookups each |

The smallest segment of an average campaign has about 3,300 users, so a campaign now costs a few thousand lookups instead of about 20,000 inserts. If *m* is the size of a campaign's smallest segment, that's **O(s + c·m)**: build everything once, then pay only for the smallest segment per campaign.

### What's still slow

Every check is still a **hash lookup**: hash the ID, find the bucket, follow the chain, compare. And a `HashSet<int>` spends about 16 bytes per member, so the 16 sets add up to about 2.6 MB. Users are checked in a random order, so most lookups jump to a part of that memory that isn't in the CPU cache yet.

That's what a general-purpose set costs when it has to handle *any* `int`. Ours don't: user IDs run from 1 to 50,000.

> Building the index once is the change that matters most. If the segments were small, you could stop here.
