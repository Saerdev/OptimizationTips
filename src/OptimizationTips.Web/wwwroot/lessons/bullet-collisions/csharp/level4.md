### A uniform grid, rebuilt every frame

Cut the screen into square **cells of 36 × 36 px** (72 × 41 cells) and drop every enemy into the cell that holds its center. A bullet can only touch an enemy less than 36 px away on both axes, so that enemy's center is in the bullet's own cell or one of the **8 around it**. Each bullet checks those 9 cells, and nothing else.

Everything moves, so the grid is rebuilt from scratch every frame. That's cheap, because it's a **counting sort**:

1. Clear the per-cell counters, then count the enemies in each cell.
2. Running totals turn the counts into positions: after this, `cellStart[c]` is where cell c *ends*.
3. Place each enemy by decrementing its cell's counter. When all are placed, `cellStart[c]` is where cell c *starts*, and cell c's enemies are `cellStart[c]` up to `cellStart[c + 1]`.

The enemies' positions, radii and IDs are copied into flat arrays in cell order, so the cells a bullet checks are next to each other in memory. The three cells of one row are even one contiguous range. No lists per cell, no allocation: the arrays live across frames.

| | Pairs tested per frame (170 bullets) | Extra work per frame |
|---|---|---|
| Level 1 | 85,000 | a `List` per bullet |
| Level 2 | 85,000 | — |
| Level 3 | ~2,500 | two sorts |
| Level 4 | ~160 | a counting sort of the enemies, O(e + cells) |

Here **k** is the number of candidate pairs in the 3 × 3 neighborhoods, so a frame costs **O(b + e + k)**: linear in the number of objects, plus the pairs that are genuinely close. Press **Benchmark** to compare all four.

### Choosing the cell size

- **Too small**, and a big enemy spans many cells: either you insert it into all of them, or every query must look further than 3 × 3.
- **Too big**, and each cell holds many enemies that aren't close, so the narrow phase does more work again. At the size of the screen you're back to level 2.
- **The rule of thumb:** a cell about as large as the biggest reach (here the largest bullet plus largest enemy radius). Then 3 × 3 cells is always enough, each object goes into exactly one cell, and no pair is found twice.

A grid shines when objects are roughly the same size and spread over a bounded area, which describes most 2D action games. It struggles with a few huge objects among many tiny ones (a boss 400 px across), or a world much larger than the part that's populated. A **spatial hash** (cell coordinates hashed into a fixed-size table) fixes the unbounded-world part.

### What real engines do

- **Quadtrees** split space recursively wherever objects are dense: good for very uneven distributions, but rebuilding them every frame costs more than a grid.
- **Bounding volume hierarchies** (trees of nested boxes around objects) handle objects of wildly different sizes. **Box2D** uses a *dynamic AABB tree*: each body's box is slightly enlarged ("fattened") so the tree only needs updating when an object leaves its fat box, not every frame.
- **PhysX** (behind Unity's 3D physics, among others) lets you choose the broad phase: incremental sweep and prune, or "multi-box pruning", which is sweep and prune inside each cell of a coarse grid. Both keep their state between frames, then the narrow phase runs the exact shape tests on the resulting pairs.

In a real project, use the engine's physics queries (overlap queries, collision layers and callbacks) before writing your own. Collision layers are a broad phase too: bullets never test against other bullets.

### Know when this trick is wrong

With 20 bullets and 10 enemies, level 2 does 200 cheap tests and beats any data structure. The grid also assumes a fixed arena and a known maximum size; if an object can be bigger than a cell, you have to handle it separately (or insert it into every cell it covers).
