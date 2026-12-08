### A preallocated pool of arrays with swap-remove

Three ideas, each common in game engines.

**1. A pool: allocate once, reuse forever.** The scenario says how many particles can ever be alive (`MaxParticles`), so the arrays are created once at that size. Slots `0..count-1` hold the live particles. Spawning writes into slot `count` and increments it; nothing is ever allocated during the simulation, so the garbage collector has nothing to do, and there are no GC pauses in the middle of an explosion.

**2. Swap-remove: O(1) removal when order doesn't matter.** To remove the particle in slot `i`, copy the *last* live particle into slot `i` and decrement `count`. One copy, no matter how many particles there are; nothing shifts.

```text
before:  [A][B][C][D][E]   count = 5, B dies
after:   [A][E][C][D]      count = 4
```

The catch is that the order changes. Particles don't care, but anything that reads them in order would, which is why the checksum in this lesson is a plain sum. (If order matters, for example draw order of transparent sprites, use the stable compaction from level 2 on the arrays instead.) Note the loop doesn't advance `i` after a removal: the particle just moved into slot `i` hasn't been updated yet.

**3. Struct of arrays (SoA).** Instead of an array of particle objects, there's one array per field: `x`, `y`, `vx`, `vy`, `life`. The CPU reads memory in 64-byte **cache lines**; one line of `x` holds 16 floats, all of them live particles you're about to update. There are no object headers, no pointers to follow, and the access pattern is a straight walk through memory, which the hardware prefetcher handles perfectly. (A `Particle[]` of structs, "array of structs", gets most of the same benefit; SoA shines when a loop only needs some of the fields, and it's the layout SIMD code wants.)

| At 2,500 particles | Allocations during the run | Removal cost |
|---|---|---|
| Level 1 | ≈ 22,000 particles + 300 list copies | search + shift: O(n) each |
| Level 2 | ≈ 22,000 particles | one pass: O(n) per frame |
| Level 3 | 0 (5 arrays, once) | swap: O(1) each |

The math per particle is identical to the other levels, in the same order, so the floats come out bit-for-bit the same. Still **O(f·n)**, but with a much smaller constant, and with **0 allocations** in the loop.

### Gotchas

- A pool has a fixed size. Decide what happens when it's full: drop the new spawn, recycle the oldest, or grow (an allocation, but a rare one). This code throws, since the scenario promises it can't happen.
- `float` (4 bytes) instead of `double` halves the memory traffic, which is why games use it. Keep the precision the same as the code you're replacing if results have to match exactly.
