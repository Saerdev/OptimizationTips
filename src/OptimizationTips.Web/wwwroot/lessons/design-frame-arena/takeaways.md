## Takeaways

- **Count allocations per frame, not per call.** A `ToList` or a lambda looks free in one method; per agent, per system, 60 times a second, it was 2.6 MB of garbage per frame.
- **Garbage turns into pauses.** The time to allocate is spread out; the time to collect lands on one frame. Native .NET hides it well, small devices and the browser don't.
- **Let the caller own the buffer.** `QueryInto(center, radius, results)` instead of returning a new collection turns every query into "fill this list", and the caller can reuse it forever.
- **Per-system buffers stop the garbage, not the duplicated work.** A buffer that's overwritten for the next entity can't carry results to the next system, so each one queries again.
- **Frame-lifetime memory is the right lifetime for per-frame data.** A bump allocator that's reset every frame makes temporaries nearly free *and* lets later systems read what earlier ones worked out. One query instead of four to seven, and a support table instead of a query per target candidate, was most of the final speedup.
- **Keep arena data plain and stack-bound.** Unmanaged structs and indices, never references; `Span<T>` and `ref struct` so the compiler stops anything from outliving the frame.

### What this design costs you

- **Readability.** `Where(...).OrderBy(...).Take(3)` said what it meant. An insertion step into a three-element array, or offsets into a shared block of sightings, has to be read carefully, and needs comments to stay correct.
- **Coupling between systems.** In level 1 every system was self-contained. Now they all depend on `FrameData`, built by `Perceive` with one radius big enough for all of them. A new system that needs a larger radius, or a different kind of query, means changing the shared step, and the "nobody moves more than 2.5 px" argument that keeps physics correct has to stay true.
- **Lifetime is your problem.** The GC used to make every mistake safe. With an arena, keeping a span (or an index into last frame's data) past `Reset` is a silent bug.
- **A fixed budget.** Someone has to size the arena for the worst frame, and check the high-water mark when the game changes.
- **When the original is right:** tools, editors, menus, turn-based logic, anything that runs once per click rather than per entity per frame. There, LINQ and fresh lists are the clearest code and cost nothing you'd notice. Start from level 2 when a system shows up in the allocation profiler, and move to an arena when several systems need the same temporary data, or when you need to *guarantee* no allocations at all.

### When *not* to bother

If the profiler shows no GC activity in your frames and the system isn't in the top of the CPU profile, leave the clean version alone. Engines often provide this already (Unity's `Allocator.Temp`, Unreal's frame allocators): use theirs rather than writing your own.
