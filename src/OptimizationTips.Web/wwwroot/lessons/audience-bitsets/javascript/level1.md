### The original: filter() through a new Set, for every campaign

For each campaign, start with the first segment's user ids, and for each other segment keep only the ids it contains: `new Set(...)` so the check is fast, then `filter` with `has`. Count what's left. It's the definition of an audience, it avoids the classic `includes`-inside-`filter` mistake, and nothing here looks expensive.

### What this does behind the scenes

For every other segment in the campaign, this:

1. **Builds a brand-new `Set`** from every id in that segment: hashing each one, filling the table, growing it as it goes.
2. Calls the arrow function once per id in the current audience, and builds a new array of the survivors.

Then the outer `map` moves on to the next campaign and does it all again, **from scratch**, even when that campaign uses the same segments. Every `Set` is built, used once, and left for the garbage collector.

### Adding it up

At the default size (300,000 users), a campaign ANDs 3 segments on average, and the segments it builds `Set`s for hold about 128,000 users between them. Across 1,200 campaigns that's:

- about **153 million** `Set` inserts, and
- about **84 million** callback calls and `has` lookups as the audience is filtered,

for 16 segments that never change. It also starts from whichever segment happens to be listed *first*. If that's "Has the mobile app" (60% of users), it filters 180,000 ids even when the next segment is "Beta tester" with 3,000. With *c* campaigns and *s* user ids across all the segment lists, every campaign hashes its own share of *s* again: **O(c·s)**, with a big constant for the hashing.

> **Spot it in code review:** `new Set(...)`, `new Map(...)` or `includes` over data that doesn't change, inside a loop or a `map` callback.

Press **Run** to see the timing, then move on to level 2.
