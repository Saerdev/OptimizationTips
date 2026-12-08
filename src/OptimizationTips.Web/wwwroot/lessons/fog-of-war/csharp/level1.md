### The original: every tile asks every unit, every tick

The code is the rule from the design doc turned straight into C#: *a tile is visible if any unit is within sight of it.* So for every tile, it asks every unit:

```csharp
visible[x, y] = units.Any(u => Distance(u.X, u.Y, x, y) <= u.Sight);
```

It's short, it's obviously correct, and it reads exactly like the spec. Then it does the whole thing again next tick, with a brand-new `bool[,]`.

### Adding it up

We'll use these letters for the rest of the lesson: **t** ticks, a **w** × **h** map, **u** units, sight radius **r**, and **m** units that move in a tick.

At the default size, that's 20 ticks × 25,600 tiles = **512,000** tile checks, and each one can call the lambda for all 40 units: up to **20 million** `Distance` calls, each with a square root. `Any` stops at the first unit that can see the tile, but about 85% of the map is fog, and a fogged tile has to hear "no" from every single unit before we know it's dark. Every tile also allocates a new closure for the lambda, because it captures `x` and `y`.

Now look at what the answer actually depends on. A unit with sight 6 can see about 110 tiles. The other 25,500 or so tiles on the map are *obviously* too far away (they're not even in the same corner), and we still compute the exact distance to every one of them, for every unit, every tick.

The time grows with **t × w × h × u**. A bigger map makes it slower, more units make it slower, and both together multiply. Switch to 80 units and run it again.

> **Spot it in code review:** a loop over every cell of a grid (or every pixel, or every customer) with `Any`, `Where` or a loop over **another** collection inside it, where each item of the inner collection can only ever affect a few cells.

Press **Run** to see the timing, then move on to level 2.
