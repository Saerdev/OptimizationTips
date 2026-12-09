## Takeaways

- **Find the quadratic loop first.** One all-pairs loop, the separation push, was about two-thirds of the frame. In a game the entity count grows during play, so an `e²` loop that is invisible in the first wave owns the frame by the third. A uniform grid sized to the interaction distance turned 2 million checks per frame into about 4,000.
- **Use one structure for several systems.** The same grid, built once per frame, served separation and bullet hits. Widening a query by how far things moved is often cheaper than rebuilding.
- **Cull before you do anything else for a thing.** Sorting every sprite in the arena and letting the renderer throw most of them away cost about 13 ms; deciding what's on screen first, and sorting only the visible units, brought it under 1 ms.
- **Shape the data for the systems that read it.** Components that update themselves through virtual calls are easy to add to, but each system pays for the object graph on every enemy. Arrays per field, one loop per system, and a stable compaction keep the data contiguous and in a known order that other passes can rely on.
- **Don't redo work whose inputs didn't change.** The HUD's counts can be kept up to date as things happen, and its text only needs rebuilding when a number on it changes.
- **Batch events and keep them as data.** A queue of hit records processed after the collision pass, and log records formatted only when they're shown, do the same job as C# events and formatted strings with less work and no per-hit allocations.
- **Measure the whole frame, then each system.** The biggest fix was obvious with a `Stopwatch` around each call in the frame loop; the smaller ones only became visible after it was gone.

### When *not* to bother

With a few hundred enemies the starting code fits in the frame budget natively with room to spare, and the component design is much easier to extend: a new enemy behaviour is a new class. If your game never has more than a few hundred things on the field, fix the all-pairs loops (they're cheap to replace with a grid) and keep the rest until a profile says otherwise. Struct-of-arrays systems pay off when the entity count is large or the platform is slow, as on WebAssembly or a low-end phone.
