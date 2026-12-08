### One clipped run per circle row

Level 3 does very little work now, so it's worth looking at what each tile update costs. For every offset in the circle, `stamp` reads `dx` and `dy` from the list, adds them to the unit's position, checks all four map edges, multiplies to get the tile index, and then branches on `delta` to decide whether this is a show or a hide. That's a lot of bookkeeping around a single `++`.

But a circle isn't a random set of tiles. Each row of it is one unbroken run, from `x - half` to `x + half`. So store just that, one number per row:

```text
sight 4:  half = 0, 2, 3, 3, 4, 3, 3, 2, 0     (rows dy = -4 .. 4)

            ....#....
            ..#####..
            .#######.
            .#######.
            #########
            ...
```

Now a stamp is two nested loops: for each row inside the map, clip the run to the map **once**, then walk straight along the flat `seenBy` array from `start` to `end`. No per-tile edge checks, no offset lookups, no multiplications, just consecutive array elements. Splitting `stamp` into `show` and `hide` also removes the `delta` branch: each one knows which way it's going.

| | Per tile, inside the loop |
|---|---|
| Level 3 | read dx and dy, 2 adds, 4 edge checks, 1 multiply, branch on delta |
| Level 4 | `seenBy[tile]++` (or `--`) and one compare |

The work is the same **t × m × r²** tile updates as level 3, so the speed-up is a constant factor, not a new shape. It comes from doing less per tile and walking memory in order, which is exactly the kind of tight loop V8's optimizing compiler handles best.

### Is it worth it?

Here, yes: this runs every tick for the whole game, the change is small, and it stays easy to read. But notice how much smaller the win is than levels 2 and 3. Changing *what* you compute (fewer tiles, fewer units) gave a factor of hundreds; tidying *how* you compute it gave less than 2×. Do them in that order.

Press **Benchmark** to compare all four levels.
