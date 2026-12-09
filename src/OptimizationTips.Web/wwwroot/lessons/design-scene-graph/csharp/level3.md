### A flat, depth-first array: update only the moved ranges

The node objects are gone. A node is now a **slot**, an index into parallel arrays (`Parent`, `Position`, `Rotation`, `Scale`, `Local`, `World`), and `Load` stores the slots in **depth-first order**: a node, then its first child and that child's whole subtree, then its second child, and so on.

```text
A small example scene, stored depth-first:

slot:     0     1     2     3      4          5      6      7         8      9
node:   root  car   body  seat  passenger  wheel  wheel  building  floor  sign
Parent:  -1    0     1     2      3          1      1      0         7      8
End:     10    7     5     5      5          6      7      10        10     10
```

Two properties fall out of that order:

1. **Parents come before children**: `Parent[i] < i` for every slot. A forward loop always reaches a parent before any of its children, so the recursion becomes a plain `for` loop: `world[i] = local[i] * world[Parent[i]]`.
2. **Every subtree is a contiguous range** `[slot, End[slot])`. The car above is slots 1 to 6; in the real scene a car, its body, wheels, seats and passengers are one run of 30 slots.

The second one is what removes the walk. `SetPose` marks a slot dirty and adds it to `dirtySlots`. `UpdateTransforms` sorts that short list (about 87 slots) and, for each dirty slot, runs the forward loop over its range. Everything in a moved node's range has moved, so there's nothing to check inside it: rebuild the local matrix if that node's own pose changed, multiply by the parent's world matrix, next slot. A dirty slot inside a range we've already done (a wheel on a car that drove) is skipped, because sorting puts the car first and its range covers the wheel.

| Per frame, 25,028 nodes | Level 2 | Level 3 |
|---|---|---|
| Nodes visited | 25,028 | ~350 |
| World matrices computed | ~350 | ~350 |
| Memory touched | 25,028 objects all over the heap | ~350 consecutive slots in each array |

The 24,700 static nodes are never looked at. The update now costs what *changed*, not what *exists*, and the frame time drops to about **15 µs** natively, a good share of it the checksum reading every world position. Building the order costs one pass at load time (a stack-based depth-first walk, then a reverse pass that adds up subtree sizes). `Game.cs` changes in one place: each animation clip is bound to its slot once, at load, instead of looking up a node object.

Many production engines store transforms this way (Unity, for example, keeps each hierarchy in one contiguous, parent-first buffer), and the rendering, culling and physics code downstream then reads `World[]` as one tight array instead of chasing node pointers.

The results are identical: every world matrix is still `local * parentWorld` with the local matrix built in the same order, so the floats are bit for bit the same as level 1's.

### What it costs

- **Changing the tree is expensive.** Reparenting a node (a passenger gets out of the car, a weapon moves from the back to the hand) or spawning a subtree means moving slots to keep the depth-first order, and every stored slot index elsewhere in the game must be fixed up. Engines handle it by appending and re-sorting lazily, or by keeping per-object hierarchies.
- **No object to hold on to.** Gameplay code gets an index, not a `SceneNode` with methods. Indices go stale when slots move; the generational-handles lesson shows how engines make that safe.
- The update relies on the invariant `Parent[i] < i`. Break it once and children quietly use last frame's parent matrix.
