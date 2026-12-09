### A uniform grid with cells the size of the aggro radius

The standard fix, from the collisions lesson: cut the map into square **cells of 400 × 400 px**, one grid per team, rebuilt every frame with a counting sort into flat arrays. An enemy within 400 px of a unit must be in the unit's own cell or one of the 8 around it, so each query only checks those 9 cells. The 3 cells of one row are next to each other in the arrays, so that's 3 tight loops.

Because the cells aren't visited in unit order any more, the tie-break ("the lower index wins") is now written out explicitly in the comparison.

| Per frame, at 5,000 units | Level 1 | Level 2 |
|---|---|---|
| Distance checks | ≈ 12.5 million | ≈ 4 million |
| Time natively | ≈ 58 ms | ≈ 3.1 ms |

About **19× faster**. The base guards and scouts now check a handful of enemies each. But look at the checks: still 4 million, about 800 per query on average. That's the battle. Its 3,000 units are packed into an area a few cells wide, so a unit in the melee finds **about 1,300 enemies** in its 9 cells and measures the distance to every one of them, to find one that's usually a few pixels away.

### Smaller cells don't fix it

The obvious idea is a smaller cell size, so a cell in the battle holds fewer units. The query must still reach 400 px in every direction, so it has to look at more cells:

| Cell size | Cells per team | Cells per query | Time (8 frames) |
|---|---|---|---|
| 800 px | 6,724 | 3 × 3 | ≈ 33 ms |
| **400 px** | 26,896 | 3 × 3 | **≈ 25 ms** |
| 200 px | 107,584 | 5 × 5 | ≈ 28 ms |
| 100 px | 429,025 | 9 × 9 | ≈ 29 ms |
| 50 px | 1.7 million | 17 × 17 | ≈ 39 ms |
| 25 px | 6.9 million | 33 × 33 | ≈ 76 ms |

Smaller cells shrink the square a query looks at towards the circle, but the battle still fills it, so the distance checks barely drop. Meanwhile the grid itself grows with the **map area**: at 50 px there are 1.7 million cells per team to clear and prefix-sum every frame, and the scouts walk hundreds of empty cells per query. Bigger cells overflow even worse. There is no cell size that's small in the battle and big in the empty desert, because a uniform grid has exactly one.

Here **k** is the number of enemies in a query's cells, so a frame costs **O(n + cells + n·k)**, and in the battle k is large.

### What's left

The problem isn't the grid, it's the uniformity. What we want is small cells where the units are and big cells where they aren't, and a query that stops as soon as it has found something close. Level 3 builds exactly that.
