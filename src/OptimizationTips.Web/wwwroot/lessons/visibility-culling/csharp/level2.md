### Only test sprites in chunks near the camera

**Culling** means rejecting whole groups of objects with one cheap test, before looking at any of them. The scenery doesn't move, so the groups can be built once, when the level loads:

1. Cut the world into **chunks** of 512 × 512 px (about 40 × 40 chunks at the default size).
2. File each sprite under the chunk that holds its **top-left corner**. Each sprite is in exactly one chunk, so nothing is ever found twice.
3. Each frame, work out which chunks can hold a visible sprite and only test the sprites in those.

A sprite can stick out of its chunk to the right and downwards, so a sprite that overlaps the view might be filed in a chunk left of or above the view. But never further than the biggest sprite (512 px): so the chunks to check run from `view.X - 512` to `view.Right`, and from `view.Y - 512` to `view.Bottom`. That margin is the whole trick for objects that cross chunk borders. (The alternative is filing a big sprite under every chunk it touches, and then making sure it's only drawn once.)

| Per frame, at 100,000 sprites | Level 1 | Level 2 |
|---|---|---|
| Chunks looked at | — | ≈ 24 |
| Bounds tests | 100,000 | ≈ 1,460 |
| Time natively | ≈ 0.6 ms | ≈ 0.06 ms |

About **10× faster**, and now the cost depends on what's **on screen**, not on the size of the map: at 250,000 sprites the world is bigger, but the camera still sees about the same 24 chunks. Here **k** is the number of sprites in those chunks, so a frame costs **O(k + v log v)**.

### Choosing the chunk size

- **Too small** (say 64 px): the margin of one largest sprite is many chunks wide, and the frame spends its time walking hundreds of mostly empty chunks.
- **Too big** (say 4,096 px): each chunk holds thousands of sprites, and you're back to testing most of them.
- A chunk **about the size of the largest object**, or a fraction of the screen, is a good starting point. Measure from there.

Real engines go further: a *hierarchy* of chunks (a quadtree, or the regions of a tile map) rejects a whole quarter of the world with one test, and 3D engines add **frustum**, **occlusion** and **distance** culling on top.

### What's left

Look at the profile now: the bounds tests take a few microseconds. Almost all the remaining time is the LINQ sort, which allocates its buffers and a new `List` every frame and re-sorts sprites whose order never changes. Level 3 gets rid of the sort entirely.
