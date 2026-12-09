## Takeaways

- **"Add one item" to an immutable array copies the array.** `Append(...).ToArray()`, `[.. old, item]` and `with { List = ... }` all build a new collection. Inside a per-event handler, that's quadratic in the number of events.
- **Copying a whole state to change one part multiplies the cost by its size.** Level 1 copied every claim's dictionary entry for every event: 20 million copies to apply 34,000 events.
- **Persistent collections make changes O(log n).** `ImmutableDictionary` and `ImmutableList` share structure between versions, so old versions stay valid without being copied. Use them when you really keep many versions alive.
- **They aren't free.** Every node is a heap object and every access chases pointers. Here they were only 2.4× faster than copying, because nobody needed the old versions.
- **Mutate privately, freeze at the boundary.** A mutable builder that never escapes, frozen once into immutable records, kept the public model and its guarantees and was 38× faster than the original.
- **Ask who can observe the state.** Immutability matters where state is shared: between threads, across an API, in a cache. Inside one method that owns its data from start to finish, it only adds copies.

### When *not* to bother

For a handful of events per object, or a state that's small, the copies are nanoseconds; keep the pure version, it's the easiest to read and test. Redux-style reducers in a UI that handles a few events per second, configuration objects built once, and request DTOs are all fine immutable and copied. And if you need every intermediate version (undo, time travel debugging, a concurrent reader on every version), persistent collections are the right tool, not a compromise.

### What this design costs you

- **Free snapshots.** Levels 1 and 2 can hand out the state after any event without copying. Level 3 has to freeze to give anyone a view mid-replay.
- **Purity and compiler help.** In level 3, `Apply` mutates its argument, and the guarantee that nobody else holds a builder rests on code review and visibility, not on the type system.
- **Two models to keep in sync.** `ClaimBuilder` mirrors `Claim` field for field. Add a field to one and forget the other, and `Freeze()` silently drops it.
- **Thread safety inside the workflow.** Builders can't be shared between threads. Parallelising the replay later means partitioning by claim, which is exactly what you'd do anyway.
- **When the original is right:** state that is shared or kept (an in-memory cache read by many requests, undo stacks, actor state passed between messages) and low event rates. There, immutability's guarantees are worth far more than the copies.
