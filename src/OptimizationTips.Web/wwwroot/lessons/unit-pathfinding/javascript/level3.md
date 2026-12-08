### A\*: search towards the goal

Dijkstra orders the heap by **g**, the cost from the start to a tile. A\* orders it by **g + h**, where **h** is an *estimate* of the cost still to go from that tile to the goal. Tiles that are cheap to reach *and* look close to the goal come out first, so the search heads for the goal instead of rippling out in every direction.

The only change from level 2 is the priority:

```js
open.push({ x, y }, nextCost + estimate(x, y));
```

### The estimate must never overestimate

That's the condition for A\* to still return the cheapest path. A heuristic that never overestimates is called **admissible**. Ours is the **Manhattan distance**, |dx| + |dy|:

- Units move in four directions, so any path to the goal needs *at least* |dx| + |dy| steps.
- The cheapest step (grass) costs 1, so those steps cost at least |dx| + |dy|.

Walls and forests only make the real cost higher. Because h is a guaranteed lower bound, when the goal comes out of the heap, nothing still in the heap can lead to a cheaper path. The cost is the same as Dijkstra's, every time. (The *route* can differ when two paths tie; any cheapest one is fine, which is why the harness only compares costs.)

Ours is also **consistent**: moving one tile changes h by exactly 1, which is never more than the step costs. That guarantees a tile's cost is final when it first comes out, so the closed set and lazy deletion from level 2 keep working unchanged.

### Choosing h

- **4-way movement:** Manhattan distance × the cheapest step cost.
- **8-way movement** (diagonals cost √2, or 14 vs 10 in integers): the **octile distance**, max(dx, dy) + (√2 − 1) · min(dx, dy).
- **Any movement:** straight-line (Euclidean) distance is admissible, but weaker than the two above on a grid.
- **h = 0** is admissible too: that's just Dijkstra. The closer h is to the real cost (without going over), the fewer tiles A\* finishes.

An overestimating h (say, 2 × Manhattan) makes A\* faster still, but it can return a path that isn't the cheapest. Some games accept that ("weighted A\*"); here it would change the answers.

### The result

On this map A\* finishes about **430 tiles per unit** instead of 2,650, roughly 6× fewer: mostly the path itself plus detours around forests and walls. Here **V'** is the number of tiles A\* finishes, so a round costs **O(u · V' log V')**.

### What's left

The data structures are right, but every tile still builds a key string, hashes it into a `Set` and two `Map`s, allocates `{ x, y }` objects and heap entries, and reads `map.tiles[y][x]`, an array of arrays of strings. For a grid we can do much better: the tiles already have perfect, dense numbers.
