## Takeaways

- **Real worlds are clustered.** Units gather at bases, chokepoints and battles. A structure tuned for an even spread (one grid cell size) is tuned for a world you don't have.
- **A uniform grid is a big step from brute force,** and the right first step: here 19× faster. But a crowd packs hundreds of units into each cell, and every query in the crowd checks all of them.
- **No single cell size fixes a clustered world.** Big cells overflow in the crowd; small cells multiply the cells to clear and walk across a big map. Measure a few sizes before you conclude anything.
- **A quadtree adapts.** Split a node only when it holds more than a bucket of units: shallow where the map is empty, deep where the battle is.
- **Prune with bounds, search nearest-first.** Nothing in a node can be closer than its box. Visit the closest children first, and once you've found something close, whole branches are skipped with one test.
- **Build trees into flat arrays.** Partition in place, keep nodes as structs in one array with child indices, reuse it every frame: no allocations, and the units of a leaf sit next to each other in memory.
- **Constant factors matter.** A node visit costs much more than a distance check. With even density, or when you need every neighbour in range, the grid is faster.

### When *not* to bother

If your units spread fairly evenly, or the map is small, keep the grid: it's simpler and, as measured here, faster. If you only have a few hundred units, the brute force loop from level 1 is a few hundred thousand cheap checks a frame and needs no data structure at all. And if your engine's physics already has a broad phase with overlap and nearest queries, use that before writing your own tree.
