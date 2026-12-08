### The original: sort the whole fleet for every request

For each request the code copies the driver array (`[...drivers]`, because `sort()` sorts in place and we don't want to scramble the caller's list), sorts it with a comparison that measures both drivers' distance to the request, and takes the first one. It reads exactly like the requirement, and the tie-break (equal distance → lower driver id) is right there in the comparison: `distanceTo(a) - distanceTo(b) || a.id - b.id`.

The letters we'll use for the whole lesson: **r** is the number of ride requests, **d** the number of drivers (3,000).

### Problem 1: sorting to find a minimum

Sorting puts *all* 3,000 drivers in order, when we only ever look at the first one. A good sort needs about d × log₂ d comparisons; with this data V8's `sort()` makes about **30,700 comparisons per request**, where finding the smallest needs 2,999.

### Problem 2: the comparison is expensive, and it's called twice

`sort()` calls the comparison for every pair it looks at, and the comparison computes **two** haversine distances. Nothing is remembered between calls, so the same driver's distance gets recomputed again and again: at the default size (1,500 requests) that's about **92 million** haversine calls to produce 1,500 answers.

And a haversine is not cheap. It needs two `Math.sin`, two `Math.cos`, a `Math.sqrt` and a `Math.asin`, each evaluated as a polynomial approximation over many instructions, compared with a fraction of a nanosecond for an addition or a comparison.

Together that's **O(r · d log d)**, with a big constant on every step.

> **Spot it in code review:** `sort(...)[0]`, `sort(...).slice(0, k)` or `toSorted(...)[0]` when only the first element or two are used. Also any comparison function that does real work (math, parsing, lookups) for each pair.

Press **Run** to see the timing, then move on to level 2.
