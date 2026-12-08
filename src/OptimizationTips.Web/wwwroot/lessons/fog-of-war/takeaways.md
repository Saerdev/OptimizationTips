## Takeaways

- **Iterate over the small thing.** "For every tile, does any unit see it?" and "for every unit, mark the tiles it sees" give the same answer. The first costs tiles × units; the second costs units × (tiles per unit). When one side is huge and each item only touches a few of the other, put the small side on the outside.
- **Use a bounding box before the exact test.** A unit can't see past `x ± sight`, `y ± sight`, so only look inside that square, clipped to the map. The exact circle check then runs on a couple of hundred tiles, not the whole map.
- **Compare squared distances.** `dx * dx + dy * dy <= r * r` is the same test as `Sqrt(...) <= r`, stays in integers, and gives exactly the same answer in every language.
- **Precompute stencils.** Every unit with the same sight radius sees the same circle shape. Work it out once (as offsets, or as one run of tiles per row) and reuse it, instead of re-deciding "is this inside the circle?" every tick.
- **Only recompute what changed.** Most units stand still most of the time. Keep a count of how many units see each tile, and when a unit moves, take its old circle off and put the new one on. Totals like "tiles visible" can be updated at the same moment a tile flips, so nothing ever scans the whole map.
- **Incremental state is a promise you have to keep.** The counts are only right if *every* change goes through the same remove/add path: a unit that dies, teleports, gets a sight upgrade or changes owner must take its old circle off first. A missed update doesn't crash, it leaves a permanent hole or a permanent window in the fog. Keep all the updates in one place, and in debug builds, recompute from scratch now and then and compare.

### When *not* to bother

If the map is small, or nearly every unit moves every tick, the full rebuild from level 2 is simpler and almost as fast: incremental updates only pay off when most of the state stays the same between ticks. And level 2 can't go out of sync, which counts for a lot in multiplayer code. If you later add walls and real line of sight, the circle stops being a fixed shape, so the stencil trick changes too (games typically cast rays or use shadowcasting per unit), but "loop over units, not tiles" and "only redo the units that moved" still apply.
