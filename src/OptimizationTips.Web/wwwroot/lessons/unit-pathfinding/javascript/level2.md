### The right data structure for each question

Dijkstra keeps asking the same three questions. Each one has a structure built to answer it:

| Question | Level 1 | Level 2 |
|---|---|---|
| Which open tile is cheapest? | `sort()` + `shift()`, O(n) or worse | `MinHeap.pop()`, O(log n) |
| Is this tile finished? | `closed.includes(...)`, O(n) | `Set.has`, O(1) |
| What's the best cost to this tile so far? | `open.find(...)`, O(n) | `Map.get`, O(1) |

We keep the `"x,y"` string keys, because `Set` and `Map` compare strings by value. Only the containers change.

### A binary heap, by hand

JavaScript has no built-in priority queue, so level 2 brings a small one: a **binary heap**. It's an array where the item at position i is never more expensive than its children at 2i + 1 and 2i + 2. That's much weaker than "sorted", and much cheaper to keep true. The cheapest item is always at position 0. `push` puts the new item at the end and swaps it upwards while it's cheaper than its parent; `pop` moves the last item to the top and swaps it downwards. Either way it's at most log₂ n swaps: about 8 for this frontier of up to ~260 tiles. (In real projects, a small npm package such as `heap-js` or `tinyqueue` does the same.)

### No "decrease key": just add it again

When we find a cheaper route to a tile already in the heap, level 1 updated the node in place. A heap can't find an item to update without searching, so we simply push the tile again with the lower cost. The cheaper copy comes out first, and when the stale copy comes out later, `closed.has` says it's finished and we skip it. This **lazy deletion** costs a few extra heap entries (about 2,820 pushes for 2,650 finished tiles here) and is how most real implementations do it.

### Adding it up

Each finished tile now costs a pop, a handful of `Set` and `Map` lookups and at most four pushes: **O(V log V)** per unit, **O(u · V log V)** in total. The search still finishes the same ~2,650 tiles per unit, but each one costs a few hundred nanoseconds instead of about 9 microseconds. The answers are identical: same algorithm, same costs.

### What's left

Look at *which* tiles Dijkstra finishes. It grows outwards in every direction equally, like a ripple, until the ripple reaches the goal. If the goal is 35 tiles east, it has also searched 35 tiles west, north and south: a diamond of about 2,650 tiles around the start, for a path of about 39 steps. Most of that work is in the wrong direction.
