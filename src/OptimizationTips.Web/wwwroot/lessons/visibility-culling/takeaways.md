## Takeaways

- **Per-frame cost should scale with what's on screen, not with the size of the world.** Level 1 got slower as the map grew while the screen looked the same. After culling, a frame only looks at the chunks near the camera.
- **Cull in groups first.** One test against a chunk's area rejects all of its sprites at once. Fine-grained tests only run for the few groups that survive.
- **Objects that cross chunk borders need a rule.** File each object under one chunk (here, its top-left corner) and widen the query by the largest object size, or file it under every chunk it touches and deduplicate. Either way, write down the maximum size.
- **Do the static work at load time.** Scenery that never moves never needs re-bucketing and never needs re-sorting. Sort it once, and every frame reuses the answer.
- **A bitmap over a precomputed order is a sort for free.** Marking ranks and reading set bits in order turns "filter, then sort" into "filter, then scan" in O(v + n/64).
- **Reuse per-frame buffers.** A draw list cleared and refilled every frame allocates once, at its high-water mark, and never again.

### When *not* to bother

On a single-screen game (a puzzle game, an arena shooter where everything is always visible), there's nothing to cull: test everything, or nothing. If you use an engine, it already culls its renderers against the camera; you only need your own culling for your own systems (AI that only runs near the player, sounds, custom draw lists). And the bitmap trick only works because the order is fixed: for objects that move every frame, a plain sort of the few visible ones is the honest answer.
