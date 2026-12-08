### The original: Dijkstra with two arrays

The code is a faithful Dijkstra. Each tile in the open list is a node object with its position, the cheapest cost found so far, and a `parent` to rebuild the path at the end. Every round it:

1. sorts `open` by cost and takes the first node with `shift()`,
2. stops if that's the goal, otherwise records its `"x,y"` key in `closed`,
3. looks at the four neighbours: skips walls and anything already in `closed`, and either adds the neighbour to `open` or lowers its cost if this route is cheaper.

The `"x,y"` strings are there because objects in JavaScript compare by reference: `{ x: 3, y: 4 } === { x: 3, y: 4 }` is `false`, so a key string is the usual way to ask "is this the same tile?".

Because every step costs at least 1 and the cheapest node always comes out first, a tile's cost is final once it leaves `open`. The first time the goal comes out, we have the cheapest path. The algorithm is right. The data structures are the problem.

The letters we'll use for the whole lesson: **u** is the number of units ordered to move, **V** the number of tiles a search touches, and **L** the length of a path. At the default size (240 units in six selections of 40), Dijkstra finishes about **2,650 tiles per unit** before it reaches the goal, for a path of about 39 steps.

### Problem 1: "is this tile finished?" scans the whole closed array

`closed.includes(key)` compares the key with every finished tile, one by one, until it finds a match. For a neighbour that *isn't* finished yet (most of them), that's the whole array. It runs four times per finished tile, and the array grows by one each time, so the work adds up to about 4 × (1 + 2 + … + V) ≈ **2V²**. Here that's around **15 million string comparisons per unit**. Building a fresh template string for every neighbour doesn't help either.

### Problem 2: the open array is sorted and scanned for every step

`open.sort(...)` runs before *every* pick. Since only one or two items changed since the last sort, V8's sort is close to a single pass, but it's still a pass with a comparison callback per item. Then `shift()` moves every remaining item down one slot, and `open.find(...)` scans the array again for each neighbour. The open array (the "frontier" around the searched area) holds up to about 260 nodes here, so this hurts less than the closed array, but it's still around a million comparisons per unit.

### Adding it up

| | Per unit | At the default size (240 units) |
|---|---|---|
| Tiles finished | ~2,650 | ~640,000 |
| Closed-array comparisons | ~15,000,000 | ~3.5 billion |
| Open-array comparisons | ~1,000,000 | ~250 million |

That's **O(u · V²)**. Double the distance to the click and V grows 4×, so each unit's search gets about **16× slower**. This is why it was fine on a small test map and freezes on a real one.

> **Spot it in code review:** `includes`, `indexOf`, `find`, `some` or `splice` on an array inside a loop that also grows that array. Membership tests belong in a `Set` or `Map`; "give me the smallest" belongs in a priority queue, not a `sort()` per step.

Press **Run** to see the timing, then move on to level 2.
