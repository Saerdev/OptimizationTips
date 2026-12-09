### Plain loops and a scratch buffer, still every frame

The first step changes *how* the stats are computed, not *when*. Every unit still recomputes everything on every frame, but the LINQ pipeline becomes loops:

- **Expired buffs** are dropped with a write-index loop (a stable compaction, so the remaining buffs keep their order), instead of `RemoveAll` with a capturing lambda.
- **Gathering** a stat's modifiers is two nested `foreach` loops over arrays and a `List`, which the compiler turns into indexed loops: no iterator objects, no delegates.
- **One scratch array** holds the modifiers for the stat being computed. It's `static` and shared by every unit, because the stats system runs on one thread, one unit at a time. It only grows if some unit ever has more than 32 modifiers on one stat.
- **Sorting** is an insertion sort by `Order`. For two or three items that are usually already in order it does one comparison per item and nothing else, and like `OrderBy` it's *stable*: modifiers with the same `Order` keep the equipment-then-buffs order, so every result matches level 1 to the last bit.

The stacking rules themselves are the same code, reading from the scratch array instead of a `List`.

| At 1,500 units, 60 frames | Level 1 | Level 2 |
|---|---|---|
| Allocations | ≈ 9 million | 0 (after the first few frames) |
| Time natively | ≈ 6–8 ms per frame | ≈ 0.8 ms per frame |

About **9× faster**, and the garbage is gone, so no GC pauses either. That's what LINQ in a hot loop costs: not the work itself, but the machinery around it.

### What's still slow

0.8 ms is a lot better, but think about what it does: 1,500 units × 6 stats, every frame, and on a typical frame about **22 of those units** had anything change. The other 98.5% gather the same modifiers, sort them into the same order and arrive at the same numbers they already had. However fast you make the calculation, running it 60 times more often than needed is still the biggest cost. Level 3 stops doing that.
