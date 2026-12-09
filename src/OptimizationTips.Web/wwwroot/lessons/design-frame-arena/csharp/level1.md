### The original: each system allocates what it needs

The structure is textbook. `World` owns the agents and a uniform grid with one method, `Nearby(center, radius)`, that lazily yields every agent within `radius`. Four system classes each run over all agents. Each one asks the world what it needs and works on the answer with LINQ:

- **AI** turns `Nearby` into a list of `Sighting` records (who, and how far), splits them into `enemies` and `allies` lists, sorts the enemies by distance and takes the closest three, sums health on both sides, and picks the candidate with the least backup with one more `OrderBy`, whose key runs a fresh `Nearby` query around each candidate to add up the health of its allies (`Support`).
- **Steering** starts a `new List<Vec2>` of forces, adds a separation force per agent from a second `Nearby` query, the flock's centre and heading from a third (`Select` + `Aggregate`), then adds them all up with `Aggregate`.
- **Physics** collects the enemies touching each agent with a fourth query and `ToArray`.
- **Render prep** builds a small `List<DrawCommand>` per agent, appends it to the frame's list, and batches the frame with `GroupBy(layer)`.

Every one of those is the idiomatic C# way to say it.

### Where the memory goes

Each query allocates an iterator. Each lambda that uses `agent` allocates a closure. Each `Where`, `Select`, `OrderBy` and `Take` allocates an iterator object; `OrderBy` adds key and index buffers; `ToList`/`ToArray` add the result and its backing array (often twice, as it grows). Every `Sighting` is its own heap object.

| At 1,000 agents, 60 frames | |
|---|---|
| Grid queries per agent per frame | 4 (sight, separation, flock, contact), plus one per target candidate |
| Allocated | ≈ 157 MB: ≈ 2.6 MB per frame, ≈ 2.7 KB per agent per frame |
| Time natively | ≈ 1.5 ms per frame |

The console shows the garbage collections. Natively, .NET's youngest generation is large and cheap to collect, so you'll see only a handful. That's the best case: on a console, a phone or in this browser build, the nursery is much smaller and each collection is a pause in the middle of a frame. The time itself is spread over everything: allocating, initializing, and running the iterator and delegate machinery around every neighbour, in every system.

Here **f** is frames, **n** agents and **k** the agents near each one, so a run costs **O(f·n·k)**, with a large constant and a steady stream of garbage.

> **Spot it in code review:** LINQ, `new List<>`, `ToArray()`, lambdas that capture locals, or `new` of small records inside a per-entity, per-frame `Update`; the same spatial query run by several systems for the same entity in the same frame.

Press **Run** to see the timing and the allocation numbers, then move on to level 2.
