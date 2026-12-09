### The original: GameObjects with a list of components

Open both files. `World.cs` is the engine's object model: `Component` (with a virtual `Update`), `GameObject` (a `List<Component>` plus `GetComponent<T>()`), and the data components. `Systems.cs` has the behaviour components, the prefabs and the frame loop.

Every frame, `Game.Run` calls `Update` on every GameObject, which calls `Update` on every enabled component in the order the prefab added them. A slime's `Seeker` asks its GameObject for the `Transform` and the `Velocity`, steers towards the player, and returns; then its `Mover` asks for the same two components again, and so on.

This is the design in almost every "how to build a game engine" tutorial, and Unity's `MonoBehaviour` model looks just like it. It reads well and it extends well. The trouble is how much bookkeeping each frame does around the little real work.

### Cost 1: `GetComponent` on every update

`GetComponent<T>()` is one line: `components.OfType<T>().FirstOrDefault()`. Each call allocates an iterator, walks the component list with a type test on every entry until it finds a match, and gives back the first one. A slime has 12 components, and its `Velocity` is sixth and its `Health` seventh.

| Per frame, 20,000 entities | Calls |
|---|---|
| `Update` calls on components | ≈ 99,000 |
| ...of which do any work | ≈ 11,000 |
| `GetComponent` calls | ≈ 16,000 |
| Iterator objects allocated | ≈ 16,000 |

Over the 120 frames that's about **1.9 million `GetComponent` calls**. At roughly 60 ns each, allocation and garbage collection included, they take about **1 ms of every frame** by themselves, to find the same references every frame. Nothing about a slime's components changes from one frame to the next.

### Cost 2: a virtual call for every component, even the empty ones

`Transform`, `MeshRenderer`, `ShadowCaster`, `AudioSource`, `Collider`, `Velocity`, `Health` and `SpawnPoint` have no behaviour, but they're components, so they inherit `Update` and the engine calls it. A rock has four components and does nothing at all, yet costs four virtual calls a frame, and there are 15,000 rocks. Each call also reads a different object somewhere on the heap (every component is its own allocation), so most of them start with a cache miss.

### Cost 3: the data is scattered

A slime's position lives in its `Transform` object, its speed in its `Velocity` object, its health in a third. Moving 3,000 things means following 6,000 references to objects spread over a heap of about 100,000 small objects.

In total: about **1.4 ms per frame** natively, before a single triangle is drawn. That's under the 16.6 ms budget on a desktop, but this is just the update of a mostly static level: physics, AI, animation, audio and rendering still need their share. On the min-spec laptop, or in the browser here (10–60× slower), the update alone eats whole frames.

The complexity is **O(f·n·c)**: frames × entities × components per entity, plus a list search for every lookup.

> **Spot it in code review:** `GetComponent`, `FindObjectOfType`, `GameObject.Find` or LINQ inside `Update`. Also components that exist only to hold data but still get an `Update` call, and an engine loop that visits every object every frame whether or not it has anything to do.

Press **Run** to see the timing, then move on to level 2.
