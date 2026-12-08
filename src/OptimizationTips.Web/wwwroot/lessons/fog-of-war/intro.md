## The ticket

> **GAME-231:** On the big maps the simulation drops below 20 ticks a second once a player has more than a few dozen units. The profiler points at `UpdateFogOfWar`.

Our strategy game hides the map under a **fog of war**. After every simulation tick it works out which tiles the player can see right now, and the renderer draws everything else darkened. The rules are simple:

- A tile is **visible** if it's within a unit's sight radius: `dx² + dy² <= sight²`, measured in whole tiles. There are no walls or hills blocking the view, it's just a circle.
- A tile is **explored** once it has been visible at least once. Explored tiles stay on the minimap, so the game has to remember them.

After each tick the game needs three numbers for the HUD and the replay check: how many tiles are **visible**, how many were **newly explored** this tick, and a **checksum** of the visible tiles, so a replay can prove it saw exactly the same fog.

The first version follows the rules word for word: for every tile on the map, ask whether any unit can see it. On the test map, 32×32 tiles with a handful of units, it took no time at all. On a full-size map with an army it runs every single tick, and most of that army is standing still, guarding a base. Nothing about what *they* can see has changed since the last tick.

### What you'll learn

- **Inverting a loop:** iterating over the small collection (units) instead of the big one (tiles), and only visiting the bounding box each unit can reach
- Swapping a square root and `distance <= radius` for an integer `dx * dx + dy * dy <= radius * radius`
- **Precomputing a stencil:** work out the circle's shape once per radius, then reuse it everywhere
- **Incremental updates:** keep a "seen by how many units" count per tile and only redo the units that moved, instead of rebuilding the world every tick
- When incremental state is worth the risk, and how to keep it from drifting out of sync
