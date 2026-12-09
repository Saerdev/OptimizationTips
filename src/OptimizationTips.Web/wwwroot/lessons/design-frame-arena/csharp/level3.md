### One scratch arena for the whole frame

The final design gives the frame its own memory: a **`FrameArena`**, one big `byte[]` and an offset. `Alloc<T>(count)` rounds the offset up for alignment, hands out the next `count × sizeof(T)` bytes as a `Span<T>`, and moves the offset on. That's the whole allocator: an add and a compare. `Reset()` at the top of every frame sets the offset back to zero, which "frees" everything from the last frame at once. Nothing is freed one at a time, there's nothing for the GC to track, and the memory is reused every frame. This is how most game engines handle per-frame temporaries.

### What the structure looks like now

- **`World.Perceive(arena)`** runs once per frame. It builds the grid in the arena (a counting sort of agent ids, with positions copied in cell order), then does **one** query per agent at the sight radius, the largest any system needs, and writes every agent's `Sighting`s (who, and the squared distance) into one arena block. The number of sightings isn't known in advance, so it takes the rest of the arena and gives back the unused end with `TrimLast`: a bump allocator can always shrink its most recent allocation.
- It returns a **`FrameData`**: spans into the arena for positions, health as the frame started, and each agent's slice of the sightings. `FrameData` is a `ref struct`, so it can only live on the stack: the compiler won't let anyone store it in a field and read it next frame, after `Reset` has handed the memory to someone else.
- The **systems** become static methods with no buffers of their own. AI first fills a `support` table in the arena (each agent's health plus that of the allies in its sight list), then reads each agent's sightings and weighs up target candidates with a table lookup instead of a query; steering takes the ones within 20 px for separation and the allies within 48 px for flocking; physics checks the enemies in the list against the contact radius (nobody moves more than 2.5 px a frame, so anyone touching now was within sight at the start). Steering still builds a list of forces per agent, but in the arena: a pointer bump, not a `List`.
- **Render prep** takes one arena block with room for four layers and closes the gaps at the end: one contiguous, batched draw list, returned as a span.

| At 1,000 agents, 60 frames | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Grid queries per agent per frame | 4 + one per target candidate | 4 + one per target candidate | 1 |
| Allocated per frame | ≈ 2.6 MB | 0 | 0 (≈ 190 KB of arena, reused) |
| Time natively | ≈ 1.5 ms | ≈ 0.4 ms | ≈ 0.12 ms |

About **3.5× faster than level 2** and **13× faster than the original** natively, with zero garbage. The biggest single win isn't the allocator itself (allocating in .NET is already a pointer bump); it's what frame lifetime made possible: one query whose results every later system can read, in flat arrays, until the frame ends.

### The rules

- **Nothing from the arena survives the frame.** A span kept until the next frame points at memory someone else is now using: no crash, just wrong data. `ref struct` and `Span<T>` make the compiler enforce most of this.
- **Only plain data.** The arena holds `unmanaged` types (ints, floats, structs of them), never references: the GC can't see inside a `byte[]`. That's why sightings store an agent's **index**, not the `Agent`.
- **Budget it.** The arena has a fixed size, chosen for the busiest frame (the console prints the high-water mark). Running out is a bug to fix by raising the budget, not by growing in the middle of a frame.
