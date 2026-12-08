## Takeaways

- **Split collision detection into a broad phase and a narrow phase.** The broad phase cheaply finds the pairs that *might* touch; the narrow phase does the exact test on those few. Testing every pair is O(n²), and almost all of that work answers "no".
- **The inner loop of an O(n²) is multiplied by everything.** A square root, a delegate call, a struct copy or a `new` that costs nothing once costs a lot when it runs for every pair, every frame.
- **Compare squared distances.** `dx² + dy² < r²` is the same test as `distance < r`, without the square root. Put the cheapest rejection (one axis) first.
- **Don't allocate per frame.** Temporary lists become garbage, and garbage becomes a collector pause in the middle of the action. Keep buffers across frames and reuse them.
- **Sort and sweep prunes on one axis.** Sort by x, slide a window: simple, and with frame coherence (insertion sort on last frame's order) the sort is almost free, unless objects teleport.
- **A uniform grid prunes on both.** Cells about the size of the largest reach, rebuilt every frame with a counting sort into flat arrays, and each object only checks its 3 × 3 neighborhood: O(n) plus the pairs that are really close.
- **Pick the structure for the data.** Grids for similar-sized objects in a bounded arena; spatial hashes for unbounded worlds; quadtrees for very uneven density; bounding volume hierarchies (Box2D's dynamic tree) for objects of very different sizes.

### When *not* to bother

With a few dozen bullets and enemies, level 2 is a few thousand cheap tests a frame; write that and move on. If you're using an engine, its physics system already has a broad phase (and collision layers, which are a broad phase too): use its overlap queries and callbacks instead of building your own. And measure first: a broad phase only helps when the pair count, not something else, is what's eating the frame.
