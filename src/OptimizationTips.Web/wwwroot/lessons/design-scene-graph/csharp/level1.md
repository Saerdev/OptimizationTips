### The original: a tree of nodes, recomputed from the root

The design is the one every engine tutorial shows. `SceneGraph.cs` has a `SceneNode` with a `Parent`, a `List<SceneNode> Children` and a local transform (`Position`, `Rotation`, `Scale`). `LocalMatrix` builds the matrix from those three, and `UpdateWorld(parentWorld)` sets `World = LocalMatrix * parentWorld` and recurses. `Game.cs` runs the frame: the animation system writes this frame's pose into the animated nodes, `UpdateTransforms` walks the tree from the root, and every 20th frame a checksum reads every world position (standing in for the renderer).

The order of the multiplication matters: in the harness's `Transform2D` (laid out like most engines' 3×2 matrix), `a * b` means "apply `a`, then `b`". So a node's world matrix is "scale, rotate, translate locally, then do whatever the parent's world matrix does". Every level in this lesson builds and multiplies matrices in exactly this order, so the floats come out bit for bit identical.

### Where the time goes

Every frame, for **every** node:

| Per node | Work |
|---|---|
| `LocalMatrix` | `CreateScale`, `CreateRotation` (a `sin` and a `cos`), `CreateTranslation`, 2 matrix products |
| `World` | 1 more matrix product |
| The walk | a recursive call, a `List` enumerator, a 24-byte matrix passed by value, a pointer to follow |

At the default size that's **25,028 nodes × 120 frames = 3 million node updates**, 9 million matrix products and 3 million sine/cosine pairs. Natively it takes about **0.6 ms per frame**. In the browser, 10 to 60 times slower, that's somewhere between a third of the 16.6 ms budget and well over all of it, for a step that changes almost nothing.

Because here's the thing: on a typical frame only about **350 nodes** move (the fans, the walkers, and the cars with everything inside them). The other **24,700** produce exactly the same world matrix they produced last frame. About 98.6% of the work recomputes answers we already had.

The design isn't wrong. "World transforms are a function of local transforms" is true, and recomputing them every frame is the simplest way to guarantee they're never stale. The cost is that the update is proportional to the size of the *scene*, not to how much of it *changed*, and a city has a lot of scene that never changes.

> **Spot it in code review:** a per-frame `Update` that recurses over a whole tree and recomputes derived data (matrices, bounds, layout) for every node. Also computed properties like `LocalMatrix => ...` that do real math (trig, allocations, products) and are read every frame.

Press **Run** to see the timing per frame, then move on to level 2.
