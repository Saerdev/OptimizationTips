## The ticket

> **GAME-603:** Big skirmishes hitch every second or so on consoles and in the web build. The profiler shows a garbage collection in the middle of those frames, and the allocation tracker says the AI, steering, physics and render-prep systems allocate about 2.6 MB *per frame* between them.

The game runs a classic frame pipeline over a thousand agents in two armies. Every frame, in order:

1. **AI** looks at everyone within sight, weighs up the odds, and picks a state (wander, attack, flee) and a target.
2. **Steering** turns that into a velocity: head for the target (or away from it), keep clear of anyone too close, and flock with nearby allies.
3. **Physics** moves everyone and applies damage from enemies they're touching; the fallen respawn at their own edge of the map.
4. **Render prep** builds the sprites for every agent, batched by layer for the GPU.

Each system was written the clean way: a `Nearby(position, radius)` query on the world's grid, then LINQ to filter, sort and project, a `new List` here and there for the temporaries, a lambda wherever it reads well. Every piece passes review. But every one of those temporaries is a heap object that lives for a few microseconds and then becomes garbage, a thousand agents times four systems, sixty times a second. A garbage collection is a pause, and it lands on whatever frame happens to be running. At 60 frames per second a frame is **16.6 ms**, and a pause of a few milliseconds on a slow device is a visible hitch.

The harness runs **60 frames** (one second). The console shows how much was allocated and how many garbage collections ran; the result line must be identical for every design.

### What you'll learn

- Where a "clean" frame pipeline allocates: iterators, closures, LINQ buffers, result lists, small records
- Giving each system **its own reusable buffers**, and what that can't fix
- A **frame arena**: a bump allocator over one big buffer, reset at the start of every frame
- Why frame-lifetime memory lets systems **share** temporary results instead of recomputing them
- The rules that keep arena memory safe: nothing outlives the frame, and `ref struct` makes the compiler check it
