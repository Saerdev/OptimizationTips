## The ticket

> **GAME-418:** Late in a match, when I box-select my army and right-click across the map, the whole game freezes for a moment before anyone moves. In a big fight that's the fight lost.

The game is a real-time strategy title played on a **tile map**: 160 × 120 tiles of grass, with patches of forest and swamp that slow units down, and stretches of cliff and ruined wall that block them completely. Units move one tile at a time, north, east, south or west. Stepping onto grass costs 1, forest 3, swamp 5.

When the player drags a box around a group of units (up to 40) and clicks a destination, every selected unit needs a **path**: the cheapest sequence of tiles from where it stands to the clicked tile, usually 20 to 45 tiles away. The AI opponents give their armies orders through the same pathfinder. It runs during the frame the orders are given, so until it returns, nothing else happens: no rendering, no input, no animation.

The first version is a textbook Dijkstra, written with the collections everyone reaches for first: a list of tiles still to look at (the **open set**), a list of tiles already finished (the **closed set**), and a linear search through them whenever it needs to know something. On the test map with a handful of units it was instant. With a full selection or two it takes seconds: every unit searches well over a thousand tiles, and every one of those steps scans the lists from the start.

### What you'll learn

- Why a list as the open or closed set turns a fast algorithm quadratic
- Priority queues (binary heaps), and hash sets for "have I seen this?"
- **A\*** and admissible heuristics: searching *towards* the goal without ever getting a worse path
- How to lay a grid out in memory: flat arrays, index arithmetic, a wall border, and reusing search state without clearing it
- **Flow fields**: one search per destination instead of one per unit, which is how strategy games move crowds, and where hierarchical pathfinding comes in
