## Takeaways

- **Don't sort to find a minimum.** A sort does O(n log n) comparisons to order everything; one pass with "best so far" does n − 1. The same goes for "top 3": keep three, don't sort thousands.
- **Watch what the comparison costs.** A sort calls its comparison over and over for the same items. If each call does real work (trigonometry, parsing, lookups), compute the keys once, or better, don't sort at all.
- **Trig is expensive compared to arithmetic.** `sin`, `cos`, `asin` and `sqrt` cost tens of nanoseconds; a subtraction and a comparison cost almost nothing. Use cheap tests to avoid expensive ones.
- **Prune with safe lower bounds.** "This driver is at least X meters away" is enough to skip them if X already loses. Derive the bound from the real formula, skip only when it's *strictly* worse, and leave a margin for floating-point rounding, and the answers stay identical.
- **Sort once, query many times.** Sorting drivers by latitude (or building a grid) costs O(d) to O(d log d) once per round and makes every one of the r requests cheap.
- **A spatial index turns "check everyone" into "check the neighborhood."** A uniform grid is simple and fast for evenly spread points; k-d trees and R-trees adapt to dense and empty areas; geohash/S2/H3 cells make proximity work in ordinary key-value stores.

### When *not* to bother

With a few hundred drivers, level 2 is a few microseconds per request; write that and move on. If the positions already live in PostgreSQL with PostGIS or in Redis, use their nearest-neighbor queries (`ORDER BY geom <-> point LIMIT 1`, `GEOSEARCH ... ASC COUNT 1`) instead of building your own index. And for a single lookup, building any index costs more than the linear scan it replaces.
