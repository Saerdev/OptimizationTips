### Sort once at load time, mark visible sprites in a bitmap

The draw order of static scenery is **(layer, bottom edge, ID)**, and none of those ever change. So sort all 100,000 sprites by it **once**, behind the loading screen, and give each sprite its **rank**: its position in that order. From then on, "sort the visible sprites" means "list the visible ranks in ascending order", and that doesn't need a sort at all:

1. **Cull** with the chunks, as in level 2. For each visible sprite, set bit number `rank` in a bitmap (`ulong[]`, one bit per sprite: 100,000 bits is 12.5 KB, and it fits in the CPU's L1 cache).
2. **Read the bits from low to high.** `BitOperations.TrailingZeroCount` finds the lowest set bit of a 64-bit word in one instruction, `bits &= bits - 1` clears it. Each bit found is the next sprite in draw order. Clear each word as you read it, and the bitmap is empty again for the next frame.

Only the words between the lowest and highest rank that was set are read: at most 1,563 words, a few microseconds of work, instead of an O(v log v) comparison sort with three keys.

### Flat arrays, reused buffers

Two more changes, both about memory:

- The chunks are **flattened** into plain arrays (a counting sort at load time, like the grid in the collisions lesson): chunk c's entries are `chunkStart[c]` up to `chunkStart[c + 1]`, and each entry has its sprite's rank and bounds right there, in `float[]` arrays. Chunks are stored row by row, so the chunks across one row of the view are **one contiguous range**. The culling loop never touches a `Sprite` object at all, only the ones it adds to the draw list.
- The **draw list is reused**: one `List<Sprite>`, cleared at the start of each frame. It grows to the busiest frame's size once, and after that a frame allocates nothing.

| Per frame, at 100,000 sprites | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Bounds tests | 100,000 | ≈ 1,460 | ≈ 1,460 |
| Sorting | LINQ, from scratch | LINQ, from scratch | none (sorted at load) |
| Allocations | several, per frame | several, per frame | none |
| Time natively | ≈ 0.6 ms | ≈ 0.06 ms | ≈ 0.006 ms |

A frame now costs **O(k + v + n/64)**: the sprites in nearby chunks, the visible ones, and a scan over the bitmap that's 64 sprites per step. From over half a millisecond to about **6 µs** natively, and the size of the map barely matters.

### The catch: things that move

All of this relies on the scenery being **static**. Units, projectiles and particles move every frame, so their chunk and their rank change too. Games usually keep them separate: the static world goes through a structure like this one, built at load time, and the (far fewer) dynamic objects are culled with a grid rebuilt per frame or simply tested one by one, then their draw items are merged with the static ones. A static sprite that does change (a door that opens, a tree that's cut down) can update its own chunk entry, as long as the change goes through one place that keeps the arrays in step.
