## Takeaways

- **Think per frame, not per run.** Anything in the update loop happens 60 times a second. A copy of the list, a `Remove`, a `new` that looks harmless once becomes thousands of operations inside a 16.7 ms budget.
- **Removing one by one is quadratic.** `List.Remove` and `indexOf` + `splice` search from the front and shift everything after the gap. With n particles and d deaths per frame that's about n × d work, and big explosions raise *both*.
- **Compact in one pass.** `RemoveAll` (C#) or a read/write-pointer loop (JavaScript) moves each survivor at most once. Same result, O(n).
- **When order doesn't matter, swap-remove.** Move the last live element into the dead slot and shrink the count: O(1) per removal, nothing shifts. Particles, bullets, enemies and pending jobs usually don't care about order; just make sure nothing else does (here the checksum is a plain sum for exactly that reason).
- **Pool what you create and destroy constantly.** Allocate the storage once, at load time, and reuse the slots. No allocations in the hot loop means nothing for the garbage collector to clean up mid-game, so no GC spikes.
- **Struct of arrays packs the hot data.** One array per field puts thousands of floats back to back, so every 64-byte cache line the CPU fetches is full of data you're about to use, and there are no object headers or pointers to chase.

### When *not* to bother

A menu with 50 sparkles doesn't need a pool; plain objects and `RemoveAll` / a compaction loop are clearer and fast enough. Swap-remove is wrong when order matters (draw order for alpha-blended sprites, a queue of events), so use a stable compaction there. And before rewriting anything, measure: if the GPU is the bottleneck, the CPU-side particle code isn't your problem.
