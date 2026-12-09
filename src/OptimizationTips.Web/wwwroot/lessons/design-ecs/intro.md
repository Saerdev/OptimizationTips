## The ticket

> **GAME-502:** The new open level runs at 40 fps on the min-spec laptop, and the profiler says almost a third of every frame is "GameObject.Update". Nothing in the level is doing anything interesting: most of it is rocks. Can the engine team find out where the time goes before we start cutting content?

The engine uses the component model every tutorial teaches. A **GameObject** is a bag of **components**: a `Transform` for where it is, a `MeshRenderer` for what it looks like, a `Collider`, a `Velocity`, and behaviour components such as `Seeker` (chase the player) or `Spinner` (turn the windmill). To make a new kind of thing, a designer combines components; to add a new behaviour, a programmer writes one small class with an `Update` method. Behaviours find their neighbours with `GetComponent<T>()`, exactly like in Unity.

It's a good design. Each class is tiny and testable, prefabs are just lists, and nobody has to touch the engine to add a feature. It was fast enough for the first levels, which had a few hundred objects.

The open level has **20,000** things placed in it, and like most levels it's mostly scenery: about 15,000 rocks, trees and fences, 1,000 windmills, 1,000 coins, 1,000 birds and 2,000 slimes. Every frame the engine walks every GameObject and calls `Update` on every component, about **99,000 virtual calls**, and 88,000 of them are empty. The 11,000 that do work call `GetComponent` about 16,000 times between them to find the data they need.

The harness simulates **120 frames** (2 seconds) of the level. Every level of the lesson must produce the same deaths and the same checksum of every position, rotation and health value.

### What you'll learn

- What a `GetComponent<T>()` call in `Update` costs, and why "cache it in `Start`" is the first rule of component code
- Why a virtual call per component per frame adds up even when the method is empty
- **Entity component systems**: entities as ids, components as plain structs in arrays, behaviour in systems that loop over them
- **Archetypes**: grouping entities by their exact component set, so a system only visits entities that match, in packed rows
- What you give up for it, and what a new feature costs in each design (the change request at the end)
