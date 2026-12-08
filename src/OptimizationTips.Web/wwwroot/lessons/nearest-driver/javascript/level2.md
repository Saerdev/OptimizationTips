### Keep the best so far

We don't need the drivers in order. We need the one with the smallest distance, and that takes a single pass: compute each driver's distance once, and remember the best one seen so far.

```js
if (meters < bestMeters || (meters === bestMeters && driver.id < bestId)) {
  bestId = driver.id;
  bestMeters = meters;
}
```

The tie-break moves from the sort comparison into this `if`, so the answers stay identical to level 1's. (`Math.min(...drivers.map(distanceTo))` is tempting, but it tells you the distance, not *which* driver, and it builds an array of 3,000 numbers to do it.)

| | Per request | At the default size (1,500 requests) |
|---|---|---|
| Level 1 | ~30,700 comparisons, ~61,000 haversines | ~92 million haversines |
| Level 2 | 3,000 comparisons, 3,000 haversines | 4.5 million haversines |

That's **O(r · d)**: no more log d, no copy of the array, and a single trig evaluation per driver instead of about 20.

### Still doing all the trigonometry

This is the version most people should write first, and for a few hundred drivers it's all you need. But look at what it still does: for a rider at the central station, it carefully computes the exact great-circle distance to a driver at the airport, 15 km away, with sines and cosines. The answer will be about 200 m away; most of those 3,000 distances are obviously hopeless.

"Obviously" is the key word. If we can *prove* a driver can't win with a much cheaper test, we can skip the expensive one. That's level 3.
