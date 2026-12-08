### One search per destination: a flow field

Turn the search around. Instead of searching from each unit to the goal, run **one Dijkstra backwards from the goal**. It computes, for every tile it finishes, the cost to walk from that tile to the goal, and which neighbour to step onto next. That map of arrows is a **flow field**: any unit standing anywhere on it just follows the arrows downhill.

Running it backwards needs one careful detail: walking from a neighbour onto `current` costs `cost[current]`, so that's what we add when the search spreads from `current` to its neighbour.

```js
const nextCost = costToGoal[current] + cost[current];
```

### When to stop

A full flow field covers the whole map, which is what you'd want if units keep arriving or get pushed around. We only need the tiles where this group stands, so we count them, and stop as soon as all of them are finished. Dijkstra finishes tiles in order of cost, so each unit's cost is final when its tile comes out, exactly like the goal tile in a forward search.

The work per group is one search that reaches the *farthest* unit, about 2,500 tiles, instead of forty A\* searches of ~430 tiles each (~17,000). Then each unit walks the arrows to build its path, which is just L steps.

| | Tiles finished at the default size (240 units, 6 groups) |
|---|---|
| Level 1, 2 (Dijkstra per unit) | ~640,000 |
| Level 3, 4 (A\* per unit) | ~104,000 |
| Level 5 (one flow field per destination) | ~15,000 |

Here **g** is the number of distinct destinations, so a round costs **O(g · V log V + u · L)**. The more units share a destination, the bigger the win: a 40-unit selection costs about the same as a 10-unit one.

### Flow fields in real games

Strategy and tower-defense games with big crowds use exactly this. In a tower-defense game every enemy heads for the same exit, so one flow field, recomputed only when the player builds a tower, steers all of them. Flow fields also make crowds behave better: units don't all queue up on one identical "best" path, and a unit that gets pushed off its route is still on the field.

### Bigger maps: hierarchical pathfinding

On a really big map, even one search per destination is a lot. **Hierarchical pathfinding** (HPA\*) splits the map into chunks of, say, 16 × 16 tiles, and precomputes the costs between the entrances on chunk borders. A search first plans a route over the much smaller graph of chunks, then only does detailed tile-level work inside the chunks on that route. Precomputed chunk graphs only need updating for the chunk where a wall was built or destroyed. Many games combine the ideas: a high-level path over chunks, and a flow field per chunk along it.

### Know when this trick is wrong

A flow field pays off when several units share a destination. If every unit goes somewhere different (scouts, workers to different mines), level 4's A\* per unit is the right tool. And without the early stop, a flow field spreads over the whole map: for a single unit going a short distance, that's far more work than one A\* search. Finally, if this still runs on the main thread, consider moving pathfinding into a Web Worker so a slow frame never freezes the page.
