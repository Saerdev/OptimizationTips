### Keep the best so far

We don't need the drivers in order. We need the one with the smallest distance, and that takes a single pass: compute each driver's distance once, and remember the best one seen so far.

```csharp
if (meters < bestMeters || (meters == bestMeters && driver.Id < bestId))
{
    bestId = driver.Id;
    bestMeters = meters;
}
```

The tie-break moves from the sort comparison into this `if`, so the answers stay identical to level 1's.

| | Per request | At the default size (500 requests) |
|---|---|---|
| Level 1 | ~37,600 comparisons, ~75,000 haversines | 37.6 million haversines |
| Level 2 | 3,000 comparisons, 3,000 haversines | 1.5 million haversines |

That's **O(r · d)**: no more log d, and a single trig evaluation per driver instead of about 25. No copy of the list, no allocations.

### Still doing all the trigonometry

This is the version most people should write first, and for a few hundred drivers it's all you need. But look at what it still does: for a rider at the central station, it carefully computes the exact great-circle distance to a driver at the airport, 15 km away, with sines and cosines. The answer will be about 200 m away; most of those 3,000 distances are obviously hopeless.

"Obviously" is the key word. If we can *prove* a driver can't win with a much cheaper test, we can skip the expensive one. That's level 3.
