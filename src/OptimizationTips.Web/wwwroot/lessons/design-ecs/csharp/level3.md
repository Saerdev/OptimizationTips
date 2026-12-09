### Component arrays and systems

This level turns the design inside out. It's the core idea of an **entity component system (ECS)**:

- An **entity** is just a number, 0 to n−1. There's no GameObject class.
- A **component** is a plain struct of data with no methods: `Transform { X, Y, Rotation }`, `Velocity { X, Y }`. Each component type is stored in **its own array**, indexed by entity id: `world.Transforms[e]`, `world.Velocities[e]`.
- A bit mask per entity, `world.Masks[e]`, says which components it has. `Mover` and `LavaDamage` had no data at all, so they become **tags**: just a bit.
- Behaviour lives in **systems**: one static method per behaviour that loops over all entities and updates the ones whose mask has every component it needs.

```csharp
const Components query = Components.Transform | Components.Velocity | Components.Mover;
for (int e = 0; e < world.Count; e++)
{
    if (!world.Has(e, query)) continue;
    ref var transform = ref world.Transforms[e];
    ref var velocity = ref world.Velocities[e];
    transform.X += velocity.X * dt;
    ...
}
```

The frame loop runs five systems in a fixed order: `Spin`, `Seek`, `Move`, `Lava`, `Regenerate`. That's the order each slime's components used to update in, and since no system reads another entity's data, running "every entity's seek, then every entity's move" gives exactly the same floats as "this slime's seek, then its move".

### Why it's faster

| Per frame, 20,000 entities | Level 2 | Level 3 |
|---|---|---|
| Virtual calls | ≈ 99,000 | 0 |
| Heap objects touched | ≈ 100,000 | 0 (12 arrays) |
| Mask tests | — | 100,000 (5 systems × 20,000) |
| Entities updated | 11,000 | 11,000 |

- **No calls per component.** A system is one loop with the code inline. The JIT can keep `dt` and the player's position in registers for the whole loop.
- **The data a loop needs is next to each other.** `Move` reads `Transforms` and `Velocities`, two arrays of floats walked from start to end. The hardware prefetcher sees the pattern and loads cache lines before they're needed, instead of waiting on a miss per object.
- **Data components cost nothing.** `MeshRenderer`, `ShadowCaster`, `AudioSource` and `Collider` are arrays that no system in this lesson reads, so they're never touched. The renderer would read them in its own loop.

About **0.08 ms per frame**: between 4 and 5× faster than level 2.

### What it costs

- **Memory for components an entity doesn't have.** Every array has a slot for every entity, so there's room for 20,000 `Seeker`s and 2,000 slimes to use them. With 11 component arrays, that is mostly empty space. Real ECS libraries avoid this with *sparse sets*: a packed array of the components that exist, plus an index from entity to slot.
- **Behaviour is no longer next to its data.** To find out what a slime does, you read the systems, not the slime. That's the deal ECS makes everywhere.

### What's still slow

Each system still visits **all 20,000 entities** to find its 2,000 or 3,000. That's 100,000 mask tests per frame to update 11,000 entities, and because the level's things are placed in no particular order, the `if` jumps unpredictably: the CPU guesses wrong on a good share of them, and each wrong guess throws away about 15 cycles of work. Level 4 removes the test altogether.
