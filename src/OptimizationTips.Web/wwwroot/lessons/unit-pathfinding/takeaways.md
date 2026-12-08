## Takeaways

- **A list is not a set.** `Contains`, `Any`, `includes` and `find` scan from the start. Inside a loop that grows the same list, that's quadratic. "Have I seen this?" belongs in a `HashSet`/`Set` (or a flag array); "what's the best cost so far?" in a `Dictionary`/`Map` (or a cost array).
- **"Give me the cheapest" is a priority queue.** A binary heap does it in O(log n) without ever sorting. In C# that's `PriorityQueue<TElement, TPriority>`; in JavaScript, a 40-line class or a small package. Push duplicates and skip stale entries instead of updating in place.
- **A\* is Dijkstra with a sense of direction.** Order by cost so far + an estimate of the rest. If the estimate never overestimates (admissible: Manhattan for 4-way moves, octile for 8-way, both times the cheapest step), the answer is still the cheapest path, found while exploring a fraction of the map.
- **Grids want flat arrays.** Number the tiles y × stride + x, pad with a wall border, and every lookup is arithmetic plus one array read. Reuse the arrays across searches and stamp them with a search number instead of clearing them.
- **Many units, one destination: one search.** A flow field from the goal answers "how do I get there from here?" for every unit at once. That's how strategy and tower-defense games move crowds.
- **Big maps need hierarchy.** Plan over chunks first (HPA\*), then refine locally, and only recompute the chunks that change.

### When *not* to bother

For a puzzle game on a 20 × 20 board, level 2 is plenty, and it's the change that matters most: never put a growing list where a set or heap belongs. If your engine already ships a pathfinder or navigation mesh (most do), use it, and tune its settings before writing your own. And if units rarely share destinations, stop at level 4: a flow field per unit is just a slower A\*.
