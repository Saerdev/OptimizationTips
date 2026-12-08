### A grid is already an index: use flat arrays

Every tile has a natural number: its position in the grid, row by row. Once per frame, we copy the step costs into one flat `int[]` and from then on a tile *is* an `int`:

- **index = y × stride + x.** One multiply and an add, instead of hashing a tuple and probing a table.
- **Neighbours are arithmetic:** north is `index - stride`, south `index + stride`, west `index - 1`, east `index + 1`.
- **A border of walls** around the map (that's why the stride is width + 2) means a neighbour index is always valid, so there's no bounds check: a border tile costs 0, which means wall, and the search never enters it.
- The `Dictionary` and `HashSet` from level 3 become plain arrays indexed by tile: `bestCost[]`, `cameFrom[]`, `closedIn[]`.

### Memory layout

A `Terrain[,]` is one block of memory too, but every `Tiles[x, y]` access computes the position from two indexes and checks both against their bounds, and `StepCost` adds a `switch` on top. The flat `stepCost[]` is a single bounds-checked read of an `int`.

Layout also decides what's *near* in memory. Our array is row by row, so east and west neighbours sit next to each other, and north and south are one row (162 ints, about 650 bytes) away. The whole search state for this map is a few arrays of 20,000 ints: small enough to stay in the CPU's caches. A `Dictionary<(int, int), int>` with the same data spreads entries, buckets and hash codes over far more memory.

### Don't clear: stamp

Each unit's search needs "nothing seen yet". Clearing four arrays of 20,000 ints for every unit would cost more than the search itself, which only finishes about 250 tiles. Instead, each search gets a number (unit 1, unit 2, …), and `closedIn[tile] == search` means "finished *in this search*". Anything left over from an earlier search has a different number, so it counts as untouched. Starting a new search is free.

### A heap of plain numbers

The heap stores one `long` per entry: the priority in the high 32 bits, the tile index in the low 32. Comparing two entries is one integer comparison, and the heap is a plain array that's reused across units. Like the level 2 queue, it uses lazy deletion.

### The result

The same A\*, finishing the same ~250 tiles per unit, with no allocations during a search except the final path array. Same **O(u · V' log V')**, a much smaller constant.

### What's left

All the units in a selection (30 at the default size) are going to the same tile, and each one runs its own search across mostly the same ground. Thirty searches answer what is really one question: *how do I get from anywhere around here to that tile?*
