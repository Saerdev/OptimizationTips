### A grid is already an index: use typed arrays

Every tile has a natural number: its position in the grid, row by row. Once per frame, we copy the step costs into one flat `Int32Array` and from then on a tile *is* a number:

- **index = y × stride + x.** One multiply and an add, instead of building a string and hashing it.
- **Neighbours are arithmetic:** north is `index - stride`, south `index + stride`, west `index - 1`, east `index + 1`.
- **A border of walls** around the map (that's why the stride is width + 2) means a neighbour index is always inside the array, so there's no bounds check: a border tile costs 0, which means wall, and the search never enters it.
- The `Set` and `Map`s from level 3 become typed arrays indexed by tile: `bestCost`, `cameFrom`, `closedIn`.

### Memory layout

`map.tiles[y][x]` is an array of row arrays, each holding references to strings: two lookups and a pointer chase before we even know the terrain, and then `STEP_COST[...]` looks the string up in an object. An `Int32Array` is one contiguous block of raw 32-bit integers, with no boxing and no hidden-class checks: reading `cost[next]` is about as cheap as JavaScript gets.

Layout also decides what's *near* in memory. Our array is row by row, so east and west neighbours sit next to each other, and north and south are one row (162 ints, about 650 bytes) away. The whole search state for this map is a few arrays of 20,000 ints: small enough to stay in the CPU's caches. A `Map` with string keys spreads its entries, and the strings themselves, over far more memory, and creates garbage for the collector on every search.

### Don't clear: stamp

Each unit's search needs "nothing seen yet". Clearing four arrays of 20,000 ints for every unit would cost more than the search itself, which only finishes about 430 tiles. Instead, each search gets a number (unit 1, unit 2, …), and `closedIn[tile] === search` means "finished *in this search*". Anything left over from an earlier search has a different number, so it counts as untouched. Starting a new search is free.

### A heap of plain numbers

`TileHeap` keeps priorities and tile indexes in two `Int32Array`s side by side instead of an array of `{ priority, value }` objects. It moves numbers, never allocates while searching, and is reused across units. Like the level 2 heap, it uses lazy deletion.

### The result

The same A\*, finishing the same ~430 tiles per unit, with no allocations during a search except the final path. Same **O(u · V' log V')**, a much smaller constant.

### What's left

There are up to 40 units in each group, all going to the same tile, and each one runs its own search across mostly the same ground. Forty searches answer what is really one question: *how do I get from anywhere around here to that tile?*
