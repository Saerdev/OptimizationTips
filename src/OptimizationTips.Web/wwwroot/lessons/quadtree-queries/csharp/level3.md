### A quadtree that splits where the units are

A **quadtree** starts with one node covering the whole map. Any node holding more than **32 units** (the *bucket size*) splits into four quadrants, and each quadrant does the same. Empty desert stays one big node; the battle keeps splitting until each leaf holds a handful of units. The cells adapt to the density, which is exactly what the grid couldn't do.

### Building it every frame, without allocating

The units move every frame, so each team's tree is rebuilt from scratch, into arrays that are reused:

1. Copy the team's positions into flat arrays.
2. For a node, **partition** its range of the arrays in place: top half before bottom half, then left before right within each. That's the same in-place partition quicksort uses, and it leaves each quadrant's units as one contiguous range.
3. Record the node (its range and the **tight box** around its units) and recurse into the four ranges.

Nodes live in one `Node[]` array, children as four consecutive entries, so a node is a struct and a child is an index: no objects, no pointers, no garbage. A maximum depth stops units standing on the same spot from splitting forever. Building both trees takes O(n log n).

### Nearest-first search with pruning

The query keeps the best enemy found so far and its distance, starting at the aggro radius. The key fact: **no unit in a node can be closer than the nearest edge of the node's box**. So:

- If a node's box is farther away than the best distance so far, skip it and everything below it.
- Visit children **nearest-first** (a small explicit stack, pushed farthest-first).

A unit in the battle walks straight down to the leaf next to it, finds an enemy a few pixels away, and from then on almost every other node is farther than that and gets skipped. A base guard finds that the enemy tree's nodes near it are all more than 400 px away and stops after a few boxes.

| Per frame, at 5,000 units | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Distance checks | ≈ 12.5 million | ≈ 4 million | ≈ 117,000 |
| Nodes looked at | — | — | ≈ 9 per query |
| Time natively | ≈ 58 ms | ≈ 3.1 ms | ≈ 1.5 ms |

The distance checks fall by a factor of 34 compared with the grid; the time "only" halves, because a node visit costs much more than a distance check in a tight loop (a box test, a branch, a push and a pop). Overall that's about **40× faster** than brute force. Each query costs about O(log n), so a frame is **O(n log n)**.

### When a grid beats a quadtree

Be honest about that constant factor. Spread the same 5,000 units **evenly** over a 16,000 px square and the grid takes about 3.9 ms for the 8 frames, the quadtree about 10 ms. A grid wins when:

- **Density is roughly even** and the query radius is about one cell: 9 contiguous ranges, no tree walk.
- **You need all neighbours within r** (separation forces, area damage), not just the nearest: both structures must visit every result, and the grid's flat ranges do it with less overhead.
- **Everything moves every frame**: a counting sort is O(n) and very cache-friendly; a quadtree rebuild is O(n log n).
- **The world is small or bounded**, so the cells fit in memory (and a **spatial hash** handles unbounded worlds with uniform cells too).

Reach for the quadtree when density varies by orders of magnitude, when one cell size can't fit both the crowd and the empty space, and for nearest-neighbour queries that can stop early. Engines also use **loose quadtrees** (nodes slightly bigger, so moving objects rarely change node), **k-d trees** and **BVHs** for the same reasons. Measure on your real distributions: the right answer depends on the map, not the textbook.
