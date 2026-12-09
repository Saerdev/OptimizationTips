## Takeaways

- **A reference can't tell you the target is gone.** In a game, entities die all the time while others still point at them. Something has to answer "does this still exist?", and that something runs per reference, per frame.
- **Never answer it with a list.** `List.Contains` is a scan, and a "no" scans everything. Multiplied by every projectile, turret and follower, validation alone became O(r·n) per frame and most of the frame.
- **A set makes the question O(1), not free.** A `HashSet` of the living is a two-line fix and a big win, but it's a second collection to keep in sync, and every lookup still hashes and chases pointers.
- **Handles are an index plus a generation.** Store entities in a slot map, hand out `(slot, generation)`, bump the generation on destroy. Validation is one compare, lookup is one index, destroy is O(1), and a reused slot can't be mistaken for the old occupant.
- **Handles don't pin memory.** A reference keeps a dead object reachable; a handle is two integers. That's why engines hand out IDs with generations rather than raw pointers: Unreal's weak object pointers carry an index and a serial number, Bevy's `Entity` an index and a generation.
- **Keep the rules order-independent.** Tie-break by a stable id, decide when removals take effect, and the same battle plays out whether entities live in a list or in slots.

### What this design costs you

- **Every access goes through the pool.** `target.Position` becomes `enemies.Positions[target.Index]` after an `IsAlive` check. It's more ceremony, and it's easy to forget the check and read a recycled slot.
- **Debugging is less friendly.** The debugger shows `(7, 4)` instead of an `Enemy` with a name. You'll want helpers that turn a handle into something readable.
- **No methods on enemies.** Behaviour moves out of the class into systems that work on the arrays. That's great for loops over everyone, clumsier for one-off logic on one enemy.
- **Adding a field means touching the pool.** Every new per-enemy value is another array to allocate, grow and reset.

The original design is the right call when entities are few, live long, or are rarely destroyed (a dozen bosses, the player's party, UI widgets): there, references are clearer and the check costs nothing. Level 2 is a good stopping point for tools and turn-based games. Reach for generational handles when thousands of entities are created and destroyed per minute and many systems point at them.

### When *not* to bother

If nothing ever holds on to an entity across frames (it's found, used and forgotten in the same update), there's no stale reference to check. And if your engine already gives you entity IDs (most ECS frameworks do), use those instead of writing your own slot map.
