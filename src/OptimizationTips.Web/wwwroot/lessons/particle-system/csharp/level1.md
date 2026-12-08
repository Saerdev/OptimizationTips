### The original: a class per particle, `Remove()` the dead from a copy

Each frame does four things: create a `Particle` object for every spawn, update every particle, remove the dead ones, and every 30th frame record some stats. The update is fine: a few multiplies and adds per particle. The cost is in the bookkeeping around it.

**The clean-up is quadratic.** You can't `Remove` inside a `foreach` over the same list (the enumerator throws), so the code loops over `particles.ToList()` and removes from the original. Each `Remove(p)` then:

1. **searches** the list from index 0, calling `Equals` on every particle until it finds `p`, and
2. **shifts** every particle after it one slot to the left to close the gap.

Between them they touch nearly the whole list, for every dead particle. With n particles alive and d dying per frame, that's about **n × d** steps per frame, and an explosion raises both at once: thousands more particles, and a few hundred deaths per frame when they burn out.

| At 2,500 particles (f = 300 frames) | |
|---|---|
| Particles removed | ≈ 19,500 |
| Slots searched or shifted | ≈ 84 million |
| Worst single frame | ≈ 680,000 |

Double the particles and both n and d double, so the work roughly **quadruples**: at 5,000 it's about 340 million. Try it.

**It allocates every frame.** `new Particle` for every spark (about 22,000 objects in 5 seconds), plus a fresh `ToList()` copy of up to 5,800 references every frame. None of it lives long, so the garbage collector runs again and again, and a collection is a pause in the middle of your frame.

Here n is the number of live particles and f the number of frames, so the whole run is **O(f·n²)** in the worst case (d grows with n).

### Why it's a frame-time problem

On a desktop, natively, this averages well under a millisecond per frame, and it's easy to miss. But the work isn't spread evenly: it piles up on the frames where an explosion burns out. Run it on a slower device, or in WebAssembly like here, and those frames blow straight through the 16.7 ms budget.

> **Spot it in code review:** `Remove`, `RemoveAt`, `Insert` or `IndexOf` on a list inside a loop over it, `ToList()` / `ToArray()` / LINQ in a per-frame update, `new` for short-lived objects in the hot loop.

Press **Run** to see the timing, then move on to level 2.
