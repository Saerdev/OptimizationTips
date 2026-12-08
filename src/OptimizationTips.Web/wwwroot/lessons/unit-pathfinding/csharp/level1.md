### The original: Dijkstra with two lists

The code is a faithful Dijkstra. Each tile is a `Node` object with its position, the cheapest cost found so far, and a `Parent` to rebuild the path at the end. Every round it:

1. takes the cheapest node out of `open` (`OrderBy(n => n.Cost).First()`, then `open.Remove`),
2. stops if that's the goal, otherwise moves it to `closed`,
3. looks at the four neighbours: skips walls and anything already in `closed`, and either adds the neighbour to `open` or lowers its cost if this route is cheaper.

Because every step costs at least 1 and the cheapest node always comes out first, a tile's cost is final once it leaves `open`. The first time the goal comes out, we have the cheapest path. The algorithm is right. The data structures are the problem.

The letters we'll use for the whole lesson: **u** is the number of units ordered to move, **V** the number of tiles a search touches, and **L** the length of a path. At the default size (one selection of 30 units), Dijkstra finishes about **1,400 tiles per unit** before it reaches the goal, for a path of about 40 steps.

### Problem 1: "is this tile finished?" scans the whole closed list

`closed.Any(c => c.X == x && c.Y == y)` checks every finished node, one by one, until it finds a match. For a neighbour that *isn't* finished yet (most of them), that's the whole list. It runs four times per finished tile, and the closed list grows by one each time, so the work adds up to about 4 × (1 + 2 + … + V) ≈ **2V²**. Here that's around **4 million comparisons per unit**, each one a delegate call.

### Problem 2: the open list is scanned again and again

`OrderBy(...).First()` looks like a sort, but LINQ spots the pattern and does a single pass to find the minimum. `open.Remove(current)` then searches the list again for the same object and shifts everything after it down by one. And `open.FirstOrDefault(n => n.X == x && n.Y == y)` scans it once more for each neighbour. The open list (the "frontier" around the searched area) holds up to about 125 nodes here, so this hurts less than the closed list, but it's still around 300,000 comparisons per unit.

### Adding it up

| | Per unit | At the default size (30 units) |
|---|---|---|
| Tiles finished | ~1,400 | ~42,000 |
| Closed-list comparisons | ~4,000,000 | ~120 million |
| Open-list comparisons | ~310,000 | ~9 million |

That's **O(u · V²)**. Double the distance to the click and V grows 4×, so each unit's search gets about **16× slower**. This is why it was fine on a small test map and freezes on a real one.

> **Spot it in code review:** `Contains`, `Any`, `Find`, `IndexOf` or `Remove` on a `List` inside a loop that also grows that list. Membership tests belong in a `HashSet` or `Dictionary`; "give me the smallest" belongs in a priority queue.

Press **Run** to see the timing, then move on to level 2.
