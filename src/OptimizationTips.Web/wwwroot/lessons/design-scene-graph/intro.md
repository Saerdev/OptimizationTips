## The ticket

> **GAME-531:** The new city map runs fine on dev PCs and drops to 40 fps on the handheld, even standing still in an empty street. The profiler shows `Scene.UpdateTransforms` near the top of every frame, before rendering has even started.

Every engine has a **scene graph**. Each node stores a transform *relative to its parent*: a wheel knows where it sits on the car, a passenger knows which seat they're in, a hand knows it hangs off a forearm. Move the car and everything parented to it comes along for free. Once per frame, after animation has posed the nodes, the engine turns those local transforms into **world** transforms (where each node actually is), because rendering, physics, audio and AI all read world positions.

Ours is the version from the textbook: a `SceneNode` class with a `List<SceneNode>` of children, a position, rotation and scale, and an `UpdateWorld` that computes `local × parentWorld` and recurses into the children. It's short, it's correct, and it reads exactly like the diagram on the whiteboard.

The city map has **25,000 nodes**: buildings, floors, windows, signs, rooftop clutter. Almost all of them never move. Each frame a few rooftop fans spin, a few people walk and a few cars drive by with passengers: about **350 nodes, 1.4% of the scene**, change position. The update recomputes all 25,000 anyway, from scratch, with a sine and a cosine for each one. This lesson's harness simulates **120 frames** (2 seconds), and every level must produce exactly the same world positions.

### What you'll learn

- What a transform hierarchy computes each frame, and why the textbook version does it for every node
- **Dirty flags**: recompute a node only when it or one of its ancestors changed
- Why visiting 25,000 objects is expensive even when you skip the work for each one
- **Flattening** a hierarchy into arrays, parent before child, so a whole subtree is one contiguous range
- What you give up: reparenting, inserting nodes, and the convenience of an object per node
