### Only redraw the units that moved

To keep last tick's fog and just patch it, a plain `true`/`false` per tile isn't enough. If a unit walks away from a tile, is the tile now dark? Only if **no other unit** can see it either, and a boolean can't tell you that. So store a **count** instead: how many units can see each tile.

- A unit *shows* its circle: add 1 to every tile in it. A tile going from 0 to 1 just became visible.
- A unit *hides* its circle: subtract 1. A tile going from 1 to 0 just went dark.

Now a tick only touches the units that moved: hide the circle at the old position, move, show the circle at the new one. Units that stood still cost nothing at all.

```js
for (const move of map.ticks[t]) {
  const i = move.unit;
  stamp(xs[i], ys[i], sight[i], -1);   // take the old circle off
  xs[i] = move.x; ys[i] = move.y;
  stamp(xs[i], ys[i], sight[i], +1);   // put the new one on
}
```

The counts live in one flat `Int16Array` (tile `y * width + x`), and "explored" in a `Uint8Array`. Typed arrays are a single block of numbers that's zeroed when created, instead of 256 separate JavaScript arrays of booleans.

### Keep the totals up to date as you go

Counting visible tiles by scanning the map would put the 65,536-tile loop straight back. But we know exactly when a tile changes: the moment its count goes 0 → 1 or 1 → 0. So `visible`, `checksum` and `newlyExplored` are updated right there, and reading them at the end of the tick is free. This is the same idea as a dirty flag: do the work at the point where something changes, not by checking everything afterwards.

### Precompute the circle

Every unit with sight 6 sees the same circle shape, just in a different place. So `circle(r)` works out the `(dx, dy)` offsets once per radius (there are only six different radii in the game) and every stamp just walks that list. The `dx² + dy² <= r²` test now runs a handful of times in total, instead of on every tile of every square, every tick. A precomputed shape like this is often called a **stencil**.

| | Work at 160 units, 30 ticks |
|---|---|
| Level 1 | up to 315,000,000 distance checks |
| Level 2 | ~1,100,000 distance checks + 2,000,000 tiles cleared and counted |
| Level 3 | ~25,000 tile updates on the first tick + ~230,000 for the moves after it |

The work now grows with **t × m × r²**: the number of units that *move*, not the number of units, and not the size of the map. A bigger map costs nothing extra (only the memory for the counts), and a hundred more units guarding a base cost nothing per tick.

### Gotchas

- **Every change must go through the same path.** The counts are only correct if each unit's circle is added exactly once and removed exactly once. A unit that dies, gets a sight upgrade, is loaded into a transport or changes owner must call the same hide/show code. Forget one and you get a permanent hole in the fog (or a permanent blind spot), and nothing crashes to tell you.
- **Check it against the simple version.** Keep the level 2 code around. In development builds or tests, recompute from scratch every few hundred ticks and compare. Incremental code is fast; it is also where the bugs hide.
- **Mind the typed array's range.** An `Int16Array` holds up to 32,767, plenty for "units that can see this tile". A `Uint8Array` would silently wrap around at 256 units stacked on one spot, which is exactly the kind of bug that only shows up in a late-game army.
- **Moving one tile changes very little.** A unit that steps one tile still hides and shows a whole circle (~320 updates), even though only the edges really changed. You could update just the difference, but the code gets much harder to get right, and this is already fast.

Level 4 makes each stamp cheaper.
