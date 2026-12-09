### Archetype tables: iterate only what matches

The level has only five kinds of thing, and every rock has exactly the same components as every other rock. So instead of one array per component type for the whole world, this level keeps one **table per component set**, an **archetype**:

| Archetype (component set) | Rows | Columns |
|---|---|---|
| Transform, MeshRenderer, ShadowCaster, Collider | ≈ 15,000 | 4 |
| Transform, MeshRenderer, ShadowCaster, AudioSource, Spinner | ≈ 1,000 | 5 |
| Transform, MeshRenderer, Collider, Spinner | ≈ 1,000 | 4 |
| ... ShadowCaster, AudioSource, Velocity, Mover | ≈ 1,000 | 5 + 1 tag |
| ... Velocity, Health, SpawnPoint, Seeker, Regeneration, ... | ≈ 2,000 | 10 + 2 tags |

Inside a table, every column is **packed**: row `i` of `Transforms`, `Velocities` and `Healths` all belong to the same entity, there are no gaps, and a column the archetype doesn't have is simply `null`. `World.Locations` maps an entity id to its table and row for the rare code that starts from an id.

A system asks the world for the tables that have everything it needs, then loops over each one's rows:

```csharp
foreach (var table in world.Query(Components.Transform | Components.Velocity | Components.Mover))
{
    var transforms = table.Transforms.AsSpan(0, table.Count);
    var velocities = table.Velocities.AsSpan(0, table.Count);
    for (int i = 0; i < transforms.Length; i++) { ... }
}
```

`Query` checks the masks of **tables**, not of entities: five checks, once, and the answer is cached until a new archetype appears. Inside the loop there's no test at all. Every row matches.

### Why it's faster

| Per frame, 20,000 entities | Level 3 | Level 4 |
|---|---|---|
| Entities visited | 100,000 (5 × 20,000) | 11,000 |
| Mask tests | 100,000 | 0 (5 cached queries) |
| Rows touched for rocks | 75,000 | 0 |
| Memory for `Seeker` | 20,000 slots | 2,000 slots |

- **Systems never see entities they don't care about.** The 15,000 rocks are never visited by any system: their table doesn't match a single query.
- **No unpredictable branches.** The inner loops run straight through with no `if` per entity (other than the game logic itself), so the CPU's branch predictor stops guessing.
- **Dense columns.** Every byte loaded into the cache belongs to an entity the loop is about to update. Spans let the JIT drop most bounds checks, and loops like these are what SIMD code is built on.
- **Memory fits the data.** A column is only as long as the number of entities that have the component.

About **0.02 ms per frame**: roughly 4× faster than level 3 and around **75× faster than the original**. The same 20,000-entity level now fits in a sliver of the 16.6 ms frame, even in the browser.

This is how Unity's DOTS, Unreal's Mass, Bevy and flecs store entities. The complexity is **O(f·m)**, where m is the number of entities that match each system, not the number in the world.

### What it costs

- **Changing an entity's components is expensive.** Adding or removing a component changes its archetype, so its whole row has to be copied into another table and the gap in the old one filled (a *structural change*). Doing that while a system is iterating that table would break the loop, so ECS code queues such changes and applies them after the loop. You'll do exactly this in the change request.
- **Many component combinations means many small tables.** If almost every entity has a different set, the tables are tiny and you're back to jumping around. Archetypes shine when lots of entities share a shape, which in games they usually do.
- **More engine code.** `World.cs` now has tables, queries and locations. In a real project you'd use a library rather than write this yourself.
