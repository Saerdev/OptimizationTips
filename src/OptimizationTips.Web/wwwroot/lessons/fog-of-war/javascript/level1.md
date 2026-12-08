### The original: every tile asks every unit, every tick

The code is the rule from the design doc turned straight into JavaScript: *a tile is visible if **some** unit is within sight of it.* So for every tile, it asks every unit:

```js
visible[y][x] = units.some(u => distance(u.x, u.y, x, y) <= u.sight);
```

It's short, it's obviously correct, and it reads exactly like the spec. Then it does the whole thing again next tick, with a brand-new grid of arrays.

### Adding it up

We'll use these letters for the rest of the lesson: **t** ticks, a **w** × **h** map, **u** units, sight radius **r**, and **m** units that move in a tick.

At the default size, that's 30 ticks × 65,536 tiles = almost **2 million** tile checks, and each one can call the arrow function for all 160 units: up to **315 million** `distance` calls, each with a square root. `some()` stops at the first unit that can see the tile, but about 80% of the map is fog, and a fogged tile has to hear "no" from every single unit before we know it's dark.

Now look at what the answer actually depends on. A unit with sight 6 can see about 110 tiles. The other 65,400 or so tiles on the map are *obviously* too far away (they're not even in the same corner), and we still compute the exact distance to every one of them, for every unit, every tick.

The time grows with **t × w × h × u**. A bigger map makes it slower, more units make it slower, and both together multiply. Switch to 320 units and run it again.

> **Spot it in code review:** a loop over every cell of a grid (or every pixel, or every customer) with `some`, `filter`, `find` or a loop over **another** array inside it, where each item of the inner array can only ever affect a few cells.

Press **Run** to see the timing, then move on to level 2.
