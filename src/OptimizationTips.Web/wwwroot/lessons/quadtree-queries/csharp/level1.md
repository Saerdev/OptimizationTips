### The original: every unit checks every enemy

For each unit, loop over all units, skip the ones on its own team, and keep the closest enemy within range. It already does the cheap things right: squared distances (no square root), structs in a flat array, no allocation. It's about as fast as an O(n²) loop gets.

It's still O(n²).

| Per frame, at 5,000 units | |
|---|---|
| Queries (one per unit) | 5,000 |
| Distance checks | ≈ 12.5 million (every unit against ~2,500 enemies) |
| Units that end up with a target | ≈ 3,300 |
| Time natively | ≈ 58 ms |

That's **three and a half frames** of budget spent on targeting alone, on a fast desktop, natively. The browser's WebAssembly interpreter is many times slower than a native build, so here a single frame takes seconds. Double the units and it quadruples.

### Why most of it is wasted

A base guard on the far side of the map checks the distance to every enemy scout, every frame, and none of them is within 400 px. Even in the battle, a unit's nearest enemy is usually a few pixels away, yet it measures the distance to all 2,500 enemies to be sure. Almost every check answers "not in range" or "not closer than the one you have".

Here **f** is frames and **n** units, so the run costs **O(f·n²)**.

> **Spot it in code review:** a loop over all entities inside a loop over all entities ("for each unit, find the nearest enemy", "for each bullet, find what it hit"), especially in a per-frame update.

Press **Run** to see the timing, then move on to level 2.
