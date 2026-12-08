### A spatial index: a grid of 500 m cells

Once per round, lay a grid over the city with cells of about 500 × 500 m (roughly 60 × 60 cells) and drop every driver into their cell. A counting sort does it in O(d): count the drivers per cell, turn the counts into start positions (`cellStart`), then copy each driver's position and id into typed arrays, cell by cell. Every cell's drivers end up next to each other in memory.

For each request, search **rings** of cells around the request's own cell: ring 0 is the cell itself, ring 1 the 8 cells around it, ring 2 the 16 around those, and so on.

### When to stop: a lower bound for a whole ring

Every driver in ring k or further out lies beyond one of the ring's four edges, so a lower bound for all of them is the distance from the request to the **nearest edge**:

- **North/south edges:** the same bound as level 3, R × the latitude gap.
- **East/west edges:** from the second term of the haversine formula, distance ≥ 2R · √(cos(lat₁) · cos(lat₂)) · sin(Δlon / 2). Replace the square root by the **smallest cos(latitude) anywhere in the grid**: that can only make the bound smaller, so it stays safe for every pair of points, and it's computed once per round.

Before searching ring k we compute that bound, and stop as soon as it's more than the best distance plus the 1 m safety margin. In the city center the closest driver is usually in ring 0 or 1, and we stop after ring 1 or 2: about **17 haversines per request**.

| | Haversines per request | Extra work |
|---|---|---|
| Level 1 | ~61,000 | a full sort |
| Level 2 | 3,000 | — |
| Level 3 | ~50 | sort by latitude once, binary search |
| Level 4 | ~17 | build the grid once, O(d) |

Here **k** is the number of drivers in the cells we search, so a round costs **O(d + r · k)**: building the grid is linear, and each request only touches its neighborhood. Press **Benchmark** to compare all four.

### Grids, trees and hashes

- **A uniform grid** is the simplest spatial index and great when points are spread fairly evenly, like drivers in one city. Its weakness is the cell size: too big and each cell holds hundreds of drivers, too small and a request in a quiet suburb searches many empty rings.
- **k-d trees** split space recursively, alternating between latitude and longitude, so dense areas get small regions automatically. **R-trees** group nearby points (or shapes) into nested bounding boxes; they're what databases use, and they handle updates well. On npm, `kdbush` and `rbush` are small, fast implementations of both.
- **Geohashes** (and Google's S2 or Uber's H3 cells) turn a position into a string or number where nearby places share a prefix, so ordinary indexes and key-value stores can do proximity searches. They're a grid with hierarchy.
- **In practice** you often don't build this yourself. PostGIS answers `ORDER BY location <-> point LIMIT 1` with an R-tree-style (GiST) index, and Redis GEO stores positions as geohash scores in a sorted set and answers `GEOSEARCH ... BYRADIUS ... ASC COUNT 1`. If the drivers already live in one of those, ask it.

### Know when this trick is wrong

The grid costs O(d) to build. If you only ever match one request per round, level 2's single pass may be just as fast. And everything here assumes drivers stay put during a round; for continuously moving drivers you'd update cells as positions arrive rather than rebuild from scratch.
