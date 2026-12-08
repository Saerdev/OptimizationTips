### The original: new vectors every frame, `splice()` the dead from a copy

Each frame does four things: create a particle object for every spawn, update every particle, remove the dead ones, and every 30th frame record some stats. The math is a few multiplies and adds per particle. The cost is in everything around it.

**The clean-up is quadratic.** Splicing the array you're iterating skips the element that slides into the gap, so the code loops over a copy (`[...particles]`) and removes from the original. For every dead particle:

1. **`particles.indexOf(p)`** walks the array from index 0 until it finds `p`, and
2. **`particles.splice(index, 1)`** shifts every element after it one slot to the left (and allocates a one-element array of removed items).

With n particles alive and d dying per frame, that's about **n × d** steps per frame. An explosion raises both: thousands more particles, then hundreds of deaths per frame when they burn out.

| At 10,000 particles (f = 300 frames) | |
|---|---|
| Particles removed | ≈ 78,000 |
| Elements searched or shifted | ≈ 1.35 billion |
| Worst single frame | ≈ 11.5 million |

**It allocates constantly.** The vector helpers return a new `{ x, y }` every time, so each particle creates around five small objects *per frame*, plus a copy of the whole array every frame. That's millions of short-lived objects in five seconds. V8's young-generation collector is very good at this, but it still has to run, and it pauses your code when it does.

Here n is the number of live particles and f the number of frames, so the run is **O(f·n²)** in the worst case (d grows with n).

### Why it's a frame-time problem

The work isn't spread evenly: it piles up on the frames where an explosion burns out. Those are the frames that blow through the 16.7 ms budget, and they're the ones players notice.

> **Spot it in code review:** `splice`, `indexOf` or `shift` inside a loop over the same array, `[...array]` / `filter` / `map` / small object literals in a per-frame update.

Press **Run** to see the timing, then move on to level 2.
