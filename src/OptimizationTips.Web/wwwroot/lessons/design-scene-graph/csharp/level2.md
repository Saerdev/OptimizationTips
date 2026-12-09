### Dirty flags: only moved subtrees recompute

The structure stays the same: a tree of `SceneNode` objects, walked recursively from the root. What changes is that a node now **remembers** its matrices between frames and knows when they're stale.

- The local transform is stored in private fields behind properties. Every setter sets `dirty = true`. The local matrix is cached and rebuilt only when `dirty` is set, so a node that never moves pays for its `sin` and `cos` once, on the first frame.
- `UpdateWorld` takes a second argument, `parentMoved`. A node's world matrix changes if its own transform changed **or** its parent's world matrix changed, so `moved = dirty | parentMoved`, and only then does it compute `local * parentWorld`. It passes `moved` down, so a driving car drags its whole subtree (body, wheels, seats, passengers) along, and nothing else.

| Per frame, 25,028 nodes | Level 1 | Level 2 |
|---|---|---|
| Local matrices built | 25,028 | ~87 (the animated nodes) |
| World matrices computed | 25,028 | ~350 (the moved subtrees) |
| Nodes visited | 25,028 | 25,028 |

`Game.cs` didn't change at all: the dirty flag is set by the property setters, so the animation code that writes `node.Position` and `node.Rotation` gets the benefit without knowing. That's the classic version of the pattern, and it's a good one.

It's about **4×** faster. Why not 70×, when the matrix work dropped by that much?

### The walk is now the cost

Look at the last row of the table. To find the 350 nodes that moved, the update still visits all 25,028. Each visit is a method call, a `List` enumerator, a 24-byte `Transform2D` copied into the call, and a pointer to a node object somewhere on the heap. Twenty-five thousand of those per frame add up to roughly **0.15 ms**: still more than 400 ns of overhead for each node that actually moved. The flags tell us what to *skip*, but we still have to visit everything to read them.

In the tree, a node has no idea where the moved nodes are, because the structure is pointers: the only way from the root to a moving car is through the children lists. To skip unchanged parts of the scene without visiting them, we need a structure where "this node and everything below it" is something you can find without walking.

### What it costs

Two booleans and a cached matrix per node, and the discipline that every write goes through a setter (a public field that bypasses it means a stale world matrix, which shows up as an object that doesn't move when it should). That's cheap; dirty flags are almost always worth it.
