## Takeaways

- **Cost should follow what changed, not what exists.** A city of 25,000 nodes where 350 move needs 350 updates a frame. The textbook scene graph does 25,000, because "recompute everything" is the easiest way to never be stale.
- **Dirty flags skip the work.** Mark a node when its transform is set; recompute its matrix only then, and its world matrix only when it or an ancestor moved. Put the flag in the setter so callers can't forget it.
- **Skipping work still costs a visit.** A dirty-flag check inside a full tree walk still pays a call, a pointer chase and a cache miss per node. Once the math is cheap, the walk is the frame.
- **Flatten the tree parent-before-child.** In an array where `Parent[i] < i`, one forward loop replaces the recursion, and every parent is up to date before its children read it.
- **Depth-first order makes subtrees ranges.** With `End[i]`, "this node and everything below it" is `[i, End[i])`: update a moved subtree as a straight run through memory, and never touch the rest.
- **Multiply in the same order.** `local * parentWorld` in every version is why the results match bit for bit; float math isn't associative, so a refactor that regroups the products changes the answer slightly.

### What this design costs you

The object tree is the friendliest design there is: a node is a thing you can hold, rename, reparent with one line, inspect in a debugger, and attach behaviour to. The flat array gives most of that up. Reparenting or spawning a subtree means moving slots and fixing every index that pointed at them, gameplay code holds indices instead of objects, and correctness rests on an invariant (`Parent[i] < i`, ranges in depth-first order) that nothing in the type system enforces. Editors, UI trees and tools that restructure hierarchies constantly are usually better off with objects and dirty flags.

### When *not* to bother

A few hundred nodes, or a scene where most things move every frame (a particle-heavy shooter, a ragdoll pile), gains little: level 2's dirty flags cost two lines and are worth it almost everywhere, but flattening only pays when the scene is large and mostly still. If you're on an engine, its transform system is already flat; your job is to avoid touching transforms that don't need to change (setting a position to the same value every frame still marks it dirty).
