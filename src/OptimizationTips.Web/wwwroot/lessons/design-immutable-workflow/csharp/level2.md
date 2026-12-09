### Persistent collections that share structure

Keep everything immutable, but use collections designed for it. `System.Collections.Immutable` has **persistent** collections: each "change" returns a new collection, and the old one stays valid, but the two share almost all their memory.

- `ImmutableDictionary<int, Claim>` is a balanced tree. `SetItem(id, claim)` copies only the nodes on the path from the root to that key, about **log₂ 600 ≈ 10 nodes**, and the new tree points at all the other untouched subtrees.
- `ImmutableList<T>` is an AVL tree too. `Add`, `RemoveAll` and `SetItem` copy a path, not the list.

The structure is the same as level 1: the same records, the same fold, the same pure functions. Only the collection types and their methods changed (`Add` instead of `Append(...).ToArray()`, `SetItem` instead of copying the dictionary). Every old `WorkflowState` is still a complete, valid snapshot.

### What changed per event

| | Level 1 | Level 2 |
|---|---|---|
| update the claims | copy ~600 entries | ~10 new tree nodes |
| append to history | copy the whole array | ~log₂ h new nodes |
| complexity | O(e · (c + h)) | O(e · log(c + h)) |

About **47 ms** at the default size: **2.4× faster**, and it no longer gets dramatically worse as claims pile up. Copying 600 entries per event is gone.

### Why it's only 2.4×

Persistent trees have a big constant factor. Each node is a separate heap object (with its key, value, height, two child pointers), so one `SetItem` allocates around ten objects, and every lookup chases pointers through the tree instead of indexing an array. `ImmutableList.Add` is O(log n) but much slower than `List.Add`, which is usually a single store. Reading one is slower too: enumerating an `ImmutableList` walks a tree.

So level 2 is the right tool when you really do keep many versions alive at once (undo history, concurrent readers each holding a snapshot, a cache shared across threads). Here, nobody looks at the 34,000 intermediate states. We're paying for versions we immediately throw away.

`ImmutableArray<T>` would not help: it's a thin wrapper over an array, and `Add` copies it, just like level 1.
