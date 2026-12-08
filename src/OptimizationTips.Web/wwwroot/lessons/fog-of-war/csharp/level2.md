### Flip the loop: each unit marks its own square

"Is any unit close to this tile?" and "which tiles is this unit close to?" have the same answer. The second question is far cheaper, because a unit can only see tiles within `sight` of it in each direction. So turn the loops inside out: loop over the **units**, and for each one only visit the square around it, clipped to the edge of the map:

```csharp
Array.Clear(visible);
foreach (var unit in units)
    for (int y = minY; y <= maxY; y++)          // unit.Y - r .. unit.Y + r, inside the map
        for (int x = minX; x <= maxX; x++)      // unit.X - r .. unit.X + r, inside the map
            if (dx * dx + dy * dy <= rSquared)  // the corners of the square are out of range
                visible[x, y] = true;
```

The square is a **bounding box**: a cheap shape that is guaranteed to contain everything the expensive test could say yes to. You still run the exact test, but only on the few hundred tiles that have a chance.

### No square root

`Math.Sqrt(dx * dx + dy * dy) <= r` and `dx * dx + dy * dy <= r * r` mean the same thing (both sides are positive, so squaring doesn't change the comparison). The second one stays in integers: no `double`, no square root, and no worries about rounding at the edge of the circle.

| | Work at 40 units, 20 ticks |
|---|---|
| Level 1 | up to 20,000,000 distance checks (with `Sqrt`) |
| Level 2 | ~160,000 squared-distance checks + 512,000 tiles cleared and counted |

The work now grows with **t × (w × h + u × r²)**: the units only pay for the tiles near them. Notice what's left, though. Clearing the map and scanning it to count the visible tiles is now **most** of the work, and both still touch all 25,600 tiles every tick.

### Why it's still not the answer

Look at the ticket again: most of the army is standing still. Only about 9 of the 40 units move in a tick, yet every tick we wipe the map and redraw all 40 circles from nothing, then scan every tile to count them. 31 of those circles are exactly where they were a tick ago. If we could keep last tick's picture and only fix the parts that changed, most of the work would disappear.
