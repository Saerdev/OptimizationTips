## The ticket

> **GAME-561:** The new open-world map runs fine in the editor (one small test area) but loses frames as soon as the camera moves across the full level. The renderer's `BuildDrawList` takes longer the bigger the map is, even though the screen shows the same amount of stuff.

The game is a top-down 2D RPG. A level is made of **sprites**: decals on the ground (paths, puddles, grass), objects standing on it (trees, rocks, fences, houses) and things overhead (treetops and roofs the player walks under). Every frame the renderer needs a **draw list**: the sprites that are on screen, in the order they must be drawn. Layers go bottom to top, and within a layer, sprites whose feet are higher up the screen are drawn first, so a tree in front of a house covers it. Ties are broken by ID, so the order never flickers.

The first version did exactly that, every frame: test every sprite's bounds against the camera, sort what's left with `OrderBy(...).ThenBy(...)`. On the test map with a few thousand sprites, it was free.

The real map has **100,000 sprites**, and the camera only ever sees about **530** of them. At 60 frames per second you have **16.6 ms per frame** for everything, and the draw list is supposed to be a sliver of it. But testing 100,000 rectangles, 99.5% of which are nowhere near the screen, costs the same whether they're behind the player or on the other side of the world. And all that scenery never moves: its draw order is the same on every frame of the game, yet it's sorted again 60 times a second.

The harness flies the camera across the map for **300 frames** (five seconds), panning and zooming in and out. Every level must produce the same draw lists, in the same order.

### What you'll learn

- **Culling**: rejecting whole regions of the world with one cheap test before looking at individual objects
- Bucketing static objects into **chunks** at load time, and how big objects that cross chunk borders are handled
- Moving work from the frame to the loading screen: sort static data **once**
- Building a sorted draw list without a sort, using a bitmap over the precomputed draw order
- Reusing the draw-list buffer so a frame allocates nothing
