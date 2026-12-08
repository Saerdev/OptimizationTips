### A cheap test that proves a driver can't win

Look at the haversine formula again:

```
h = sin²(Δlat / 2)  +  cos(lat₁) · cos(lat₂) · sin²(Δlon / 2)
distance = 2R · asin(√h)
```

The second term can never be negative, so h is at least sin²(Δlat / 2), and working that through gives:

**distance ≥ R · |Δlat|** (with Δlat in radians)

In words: you can't be closer to someone than your north-south distance alone. That's a **lower bound**: one subtraction and one multiplication, no trigonometry. If a driver's lower bound is already bigger than the best distance we've found, that driver can't win, and we never need their real distance.

### Make the bound do the work: sort by latitude once

A bound only helps if we can skip many drivers at once. So, once per round, sort the drivers by latitude (O(d log d), shared by every request) and copy their positions into `Float64Array`s. Then for each request:

1. **Binary search** for the request's own latitude in the sorted array.
2. **Walk outwards**, north and south, always taking the side whose next driver is closer in latitude, and compute real distances as we go.
3. **Stop** as soon as the next driver's latitude gap alone is bigger than the best distance so far. Every driver further out has an even bigger gap, so none of them can win.

The best distance is usually a few hundred meters, so we stop after a thin east-west strip of the city. With this data that's about **50 haversines per request** instead of 3,000. Here **s** is the number of drivers in that strip, so a round costs **O(d log d + r · s)**.

### "Safe" has to mean safe

Pruning must never change an answer, so be precise about the edges:

- We stop only when the bound is **strictly greater** than the best distance. A driver at exactly the same distance could still win the tie-break on a lower id, so they must be checked.
- Floating-point math rounds. The computed haversine can come out a tiny fraction smaller than the true distance (on the order of nanometers here). So we only stop when the bound beats the best by a clear **1 m safety margin**. It costs nothing measurable, and it makes "provably the same answer" true for the computer's arithmetic, not just on paper.
- The final distance still comes from the same `distanceMeters` call as every other level, so results match bit for bit.

### What's left

A strip is still a strip: it runs the full 30 km east to west, and on a busy north-south avenue it can hold a lot of drivers. Bounding the search in both directions at once needs a 2D index.
