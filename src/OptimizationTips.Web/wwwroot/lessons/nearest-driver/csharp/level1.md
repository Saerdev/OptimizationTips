### The original: sort the whole fleet for every request

For each request the code copies the driver list, sorts it with a comparison that measures both drivers' distance to the request, and takes the first one. It reads exactly like the requirement, and the tie-break (equal distance → lower driver ID) is right there in the comparison.

The letters we'll use for the whole lesson: **r** is the number of ride requests, **d** the number of drivers (3,000).

### Problem 1: sorting to find a minimum

Sorting puts *all* 3,000 drivers in order, when we only ever look at the first one. A good sort needs about d × log₂ d comparisons (3,000 × 11.6 ≈ 35,000); with this data `List.Sort` makes about **37,600 comparisons per request**, where finding the smallest needs 2,999.

### Problem 2: the comparison is expensive, and it's called twice

`List.Sort` calls the comparison for every pair it looks at, and the comparison computes **two** haversine distances. Nothing is remembered between calls, so the same driver's distance gets recomputed again and again: at the default size (500 requests) that's **37.6 million** haversine calls to produce 500 answers.

And a haversine is not cheap. It needs two sines, two cosines, a square root and an arcsine, each of which the CPU evaluates as a polynomial approximation over several dozen instructions. That's about 14 ns per distance natively, compared with well under 1 ns for an addition or a comparison.

Together that's **O(r · d log d)**, with a big constant on every step.

### A trap: `OrderBy(...).First()` is *not* this slow

You might expect `drivers.OrderBy(d => Distance(d)).First()` to be just as bad. It isn't: LINQ in .NET spots the `OrderBy` + `First` combination and does a single pass to find the minimum instead of sorting, and it computes each key only once. That's an implementation detail you can't see in the code, though, and it vanishes as soon as someone adds a `.ToList()` in between. Say what you mean: if you want the minimum, ask for the minimum.

> **Spot it in code review:** a sort (`Sort`, `OrderBy`, `sort()`) followed by taking only the first element, or the first few. Also any comparison function that does real work (I/O, parsing, math) for each pair.

Press **Run** to see the timing, then move on to level 2.
