## Takeaways

- **Lookups in `Update` run every frame.** `GetComponent`, `Find` and LINQ in per-frame code turn a one-time question into thousands of searches and allocations a frame. Look things up once (in `Start`, at load time) and keep the reference.
- **Empty virtual calls still cost.** A component model that calls `Update` on every component pays for every rock, every data component and every disabled feature, 60 times a second. Work proportional to "things in the world" should be work proportional to "things that do something".
- **ECS separates data from behaviour.** Entities are ids, components are plain structs in arrays, and systems are loops over the components they need. Each loop is tight, inlinable and walks memory in order.
- **Archetypes make every row a match.** Grouping entities by their exact component set means a system iterates only the tables that match its query, over packed columns, with no per-entity test. Scenery that no system cares about is never touched.
- **Same order, same floats.** Each system ran in the order the components used to, and no system reads another entity's half-updated data, so every level produces identical results. When you restructure a simulation, decide the update order on purpose and keep it.
- **Structural changes are the price.** Adding or removing a component moves an entity between tables. Batch those changes and apply them between systems, never inside the loop.

### What this design costs you

The GameObject model is easier to read: open the slime and you see everything it does. Adding behaviour means writing one class, and designers can mix components freely without an engineer. Debugging is natural too: break on `Seeker.Update` and you're looking at one slime. In an ECS you read systems to learn what an entity does, every system has to agree on update order, and any change to an entity's components is a table move that has to be deferred. You also own (or depend on) real engine code: archetype storage, queries, entity locations, command buffers.

The object model is the right call when you have hundreds of objects rather than tens of thousands, when most of them are unique (a boss, a door, a cutscene trigger), or when iteration speed for designers matters more than frame time. Plenty of shipped games run on it. Many engines mix both: GameObjects for the few rich, one-off things, and an ECS for the crowds, bullets, particles and props.

### When *not* to bother

If the profiler doesn't show the update loop, don't restructure it. Caching component references (level 2) is cheap, safe and almost always worth it; moving to an ECS is a rewrite of how the whole game is written, so use an existing one (Unity DOTS, Unreal Mass, Bevy, flecs, Arch, DefaultEcs) rather than building your own, and only for the parts of the game that need it.
