### A preallocated pool of typed arrays with swap-remove

Three ideas, each common in game engines.

**1. A pool: allocate once, reuse forever.** The scenario says how many particles can ever be alive (`maxParticles`), so the arrays are created once at that size. Slots `0..count-1` hold the live particles. Spawning writes into slot `count` and increments it; nothing is allocated during the simulation, so the garbage collector has nothing to clean up mid-explosion.

**2. Swap-remove: O(1) removal when order doesn't matter.** To remove the particle in slot `i`, copy the *last* live particle into slot `i` and decrement `count`. One copy, however many particles there are.

```text
before:  [A][B][C][D][E]   count = 5, B dies
after:   [A][E][C][D]      count = 4
```

The order changes. Particles don't care, but anything that reads them in order would, which is why the checksum here is a plain sum. (If order matters, use the write-pointer compaction from level 2 on these arrays instead.) The loop doesn't advance `i` after a removal: the particle that just moved in hasn't been updated yet.

**3. Struct of arrays (SoA) with typed arrays.** One array per field: `x`, `y`, `vx`, `vy`, `life`. A `Float64Array` is a single contiguous block of raw doubles: no object headers, no pointers, no hidden-class checks. The CPU reads memory in 64-byte **cache lines**, so one line of `x` holds 8 particles' positions, and walking the arrays in order is exactly what the hardware prefetcher is built for.

| At 10,000 particles | Objects created during the run | Removal cost |
|---|---|---|
| Level 1 | millions (vectors, copies, splice results) | search + shift: O(n) each |
| Level 2 | ≈ 270,000 (3 per spawn) | one pass: O(n) per frame |
| Level 3 | 0 (5 typed arrays, once) | swap: O(1) each |

Still **O(f·n)**, with **0 allocations** in the loop.

### Gotchas

- `Float64Array`, not `Float32Array`: plain JS numbers are doubles, and the other levels compute in doubles. `Float32Array` would round every stored value to 32 bits and the results would no longer match (use it, with `Math.fround`, when you design for it from the start; it halves the memory).
- A pool has a fixed size. Decide what happens when it's full: drop the spawn, recycle the oldest particle, or grow. This code throws, since the scenario promises it can't happen.
- Level 2 to level 3 is a smaller step than level 1 to level 2 in raw time; the bigger win in a real game is that the frame time stops spiking, because the GC has nothing to collect.
