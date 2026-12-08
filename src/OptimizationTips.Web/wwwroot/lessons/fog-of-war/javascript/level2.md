### Flip the loop: each unit marks its own square

"Is some unit close to this tile?" and "which tiles is this unit close to?" have the same answer. The second question is far cheaper, because a unit can only see tiles within `sight` of it in each direction. So turn the loops inside out: loop over the **units**, and for each one only visit the square around it, clipped to the edge of the map:

```js
for (const row of visible) row.fill(false);
for (const unit of units)
  for (let y = minY; y <= maxY; y++)            // unit.y - r .. unit.y + r, inside the map
    for (let x = minX; x <= maxX; x++)          // unit.x - r .. unit.x + r, inside the map
      if (dx * dx + dy * dy <= rSquared)        // the corners of the square are out of range
        visible[y][x] = true;
```

The square is a **bounding box**: a cheap shape that is guaranteed to contain everything the expensive test could say yes to. You still run the exact test, but only on the few hundred tiles that have a chance.

### No square root

`Math.sqrt(dx * dx + dy * dy) <= r` and `dx * dx + dy * dy <= r * r` mean the same thing (both sides are positive, so squaring doesn't change the comparison). The second one is plain integer arithmetic: no square root, and no worries about rounding at the edge of the circle.

| | Work at 160 units, 30 ticks |
|---|---|
| Level 1 | up to 315,000,000 distance checks (with `Math.sqrt`) |
| Level 2 | ~1,100,000 squared-distance checks + 2,000,000 tiles cleared and counted |

The work now grows with **t × (w × h + u × r²)**: the units only pay for the tiles near them. Notice what's left, though. Clearing the map and scanning it to count the visible tiles is now **most** of the work, and both still touch all 65,536 tiles every tick.

### Why it's still not the answer

Look at the ticket again: most of the army is standing still. Only about 25 of the 160 units move in a tick, yet every tick we wipe the map and redraw all 160 circles from nothing, then scan every tile to count them. 135 of those circles are exactly where they were a tick ago. If we could keep last tick's picture and only fix the parts that changed, most of the work would disappear.
