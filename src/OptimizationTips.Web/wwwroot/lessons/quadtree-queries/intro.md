## The ticket

> **GAME-588:** Late-game battles on the 64k map run at 15 fps. Targeting is most of the frame. We already "fixed" this once with a spatial grid; it helps on the early-game maps, but as soon as both armies meet in the middle the frame time goes right back up.

It's a real-time strategy game. Every frame, every unit asks one question: **which enemy is nearest, within my aggro radius of 400 px?** That's the unit it will turn towards, shoot at or chase. A unit with no enemy in range gets no target. Ties go to the lower unit index, so every machine in a multiplayer match picks the same one.

The map is huge (65,536 px on a side) and the armies are anything but spread out. At the default size, **60% of the 5,000 units are packed into one big melee** in the middle of the map, a fifth guard the two bases, a group holds a bridge, and several hundred scouts roam the empty space in between. That's what real battles look like: nobody fights alone in an empty field.

The first version checked every enemy, for every unit. Someone then added a uniform grid, the textbook fix, and it's a real improvement. But a grid has one cell size for the whole map, and with this much clustering no single cell size works well: big cells overflow in the battle, small cells cost a fortune across a map this size. At 60 frames per second you have **16.6 ms per frame**. The harness simulates **8 frames** and every level must pick exactly the same targets.

### What you'll learn

- Why brute force nearest-enemy search is O(n²), and what it costs per frame
- What a **uniform grid** fixes, and why a crowd overflows its cells at **any** single cell size
- A **quadtree** with bucket splitting: cells that subdivide only where the units are
- **Nearest-first search with pruning**: skipping whole branches that can't hold anything closer
- When a plain grid is the better choice, with measurements
