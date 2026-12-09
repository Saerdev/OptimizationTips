### The original: LINQ over every modifier, every frame

`UpdateStats` reads like the design doc. Drop expired buffs, describe "all my modifiers" as one query (equipment that isn't empty, then its modifiers, then the modifiers of every active buff), and for each of the six stats filter that query, sort it by `Order`, and run the stacking rules. It's short, correct, and has no state that can go stale.

It runs for every unit, every frame, and it's expensive in three ways.

**1. The query re-runs for every stat.** `modifiers` is a *deferred* query: a recipe, not a list. Each of the six `Where` calls enumerates it from the start, through `Where`, `SelectMany`, `Concat` and a second `SelectMany`. A unit has about 12 modifiers in total, so each frame it walks them 6 times, through four layers of iterators, to find the 2 that matter for each stat.

**2. Everything allocates.** Per unit per frame: a closure for `RemoveAll` (it captures `frame`), the iterator objects of the query each time it's enumerated, a closure per `Where` (it captures `stat`), the `OrderBy` object with its key and index buffers, a `List` per stat, and an array from `Enum.GetValues`. That's **about a hundred small objects** per unit per frame.

**3. Almost all of it is wasted.** The stats only change when the unit's inputs change.

| At 1,500 units, 60 frames | |
|---|---|
| `UpdateStats` calls | 90,000 |
| ...where an input had changed | 2,799 (1,500 of them on frame 0) |
| Modifier visits through iterators | ≈ 6.3 million |
| Allocations | ≈ 9 million |
| Time natively | ≈ 6–8 ms per frame |

Here **f** is frames, **n** units, **s** stats and **m** modifiers per unit, so the work is **O(f·n·s·m log m)**, and the hidden constant (iterators, delegates, garbage) is large.

### In frames

6–8 ms is around 40% of a 16.6 ms frame, natively, for a system whose answer barely changes. The browser's WebAssembly interpreter is many times slower than a native build, so here the same code takes hundreds of milliseconds *per frame*. And the allocations show up as GC pauses on top, at random frames.

> **Spot it in code review:** LINQ (`Where`, `OrderBy`, `SelectMany`, `ToList`) inside anything called per entity per frame; a deferred query enumerated inside a loop; a value that's recomputed every frame from inputs that change once every few seconds.

Press **Run** to see the timing, then move on to level 2.
