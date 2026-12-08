### Build each segment's Set once, and walk the smallest

Two changes, both about not repeating work.

**1. Build the Sets once.** The 16 segments are the same for every campaign, so build one `Set` per segment *before* the loop and let every campaign share them. That's about 326,000 inserts in total, roughly what level 1 spends on its first eight campaigns. The other 392 campaigns get their `Set`s for free.

**2. Walk the smallest segment.** An audience can never be bigger than its smallest segment: if you're not a beta tester, you're not in "beta testers in the EU with the app", whatever else is true about you. So sort the campaign's `Set`s by `size`, walk only the smallest one, and check each user against the others with `has`. The `break` stops at the first segment the user is missing from, so most users cost a single lookup.

| | Work at 100,000 users, 400 campaigns |
|---|---|
| Level 1 | about **15,000,000** inserts into throwaway `Set`s + 8,700,000 callbacks |
| Level 2 | 326,000 inserts, once + **2,600,000** users walked, 1 to 3 lookups each |

The smallest segment of an average campaign has about 6,500 users, so a campaign now costs a few thousand lookups instead of tens of thousands of inserts.

### What's still slow

Every check is still a **hash lookup**: hash the id, find the slot, compare. A `Set` of numbers also takes a lot of memory per entry, and users are checked in random order, so most lookups land on memory that isn't in the CPU cache yet.

That's what a general-purpose `Set` costs when it has to handle *any* value. Ours don't need that: user ids run from 1 to 100,000.

> Building the index once is the change that matters most. If the segments were small, you could stop here.
