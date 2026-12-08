### The right data structure for each question

Dijkstra keeps asking the same three questions. Each one has a collection built to answer it:

| Question | Level 1 | Level 2 |
|---|---|---|
| Which open tile is cheapest? | scan the `List`, O(n) | `PriorityQueue.TryDequeue`, O(log n) |
| Is this tile finished? | `closed.Any(...)`, O(n) | `HashSet.Contains`, O(1) |
| What's the best cost to this tile so far? | `open.FirstOrDefault(...)`, O(n) | `Dictionary.TryGetValue`, O(1) |

Tiles are value tuples `(int X, int Y)`, so the hash set and dictionaries compare them by value, and no `Node` objects are created.

### How a priority queue works

`PriorityQueue<TElement, TPriority>` is a **binary heap**: an array where the item at position i is never more expensive than its children at 2i + 1 and 2i + 2. That's much weaker than "sorted", and much cheaper to keep true. The cheapest item is always at position 0. Adding an item puts it at the end and swaps it upwards while it's cheaper than its parent; taking the cheapest moves the last item to the top and swaps it downwards. Either way it's at most log₂ n swaps: about 7 for this frontier of up to ~125 tiles.

### No "decrease key": just add it again

When we find a cheaper route to a tile already in the queue, level 1 updated the node in place. `PriorityQueue` can't find an item to update, so we simply enqueue the tile again with the lower cost. The cheaper copy comes out first, and when the stale copy comes out later, `closed.Add` returns `false` and we skip it. This **lazy deletion** costs a few extra queue entries (about 1,500 enqueues for 1,400 finished tiles here) and is how most real implementations do it.

### Adding it up

Each finished tile now costs a dequeue, four hash lookups and at most four enqueues: **O(V log V)** per unit, **O(u · V log V)** in total. The search still finishes the same ~1,400 tiles per unit, but each one costs well under 200 nanoseconds instead of about 5 microseconds. The answers are identical: same algorithm, same costs.

### What's left

Look at *which* tiles Dijkstra finishes. It grows outwards in every direction equally, like a ripple, until the ripple reaches the goal. If the goal is 35 tiles east, it has also searched 35 tiles west, north and south: a diamond of about 1,400 tiles around the start, for a path of about 40 steps. Most of that work is in the wrong direction.
