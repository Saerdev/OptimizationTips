### The packed key is already an array index

Look at level 3's keys again: every one is a number from 0 to 9,999, and the chain sells most of its products in most of its stores, so nearly all of them get used. A dictionary is for keys that are *sparse* or *unpredictable*. Ours are neither, so the dictionary can go:

```csharp
var unitsSold = new int[Catalog.StoreCount * Catalog.ProductCount];   // 10,000 ints, 40 KB
int index = (sale.StoreId - 1) * width + (sale.ProductId - 1);
ref int units = ref unitsSold[index];
```

This is how 2D grids are usually stored: one flat array, row after row, indexed by `row * width + column`. (A `int[,]` would work too, but a flat array is simpler and slightly faster.)

There's no hashing, no bucket, no key comparison, and no chance of collisions. Each sale is one multiply-add and one memory access. All 40 KB of counters fit in the CPU's fastest cache, so that access is almost free.

| | Per sale |
|---|---|
| Level 1 | format, allocate, hash a string twice |
| Level 2 | combine two ints into a hash, one lookup |
| Level 3 | int hash (the int itself), one lookup |
| Level 4 | `index = store * width + product`, one array access |

Same answer as level 1, a few percent of the time. Press **Benchmark** to compare all four.

### Know when this trick is wrong

The array's size is the **whole key space**, not the number of keys you actually use. 20 × 500 is nothing. But 5,000 stores × 2,000,000 SKUs would be 10 billion slots, almost all empty: that's a job for a dictionary (level 2 or 3). The array also needs IDs you can trust: an out-of-range ID either throws or, worse, lands silently in another store's row. Validate IDs at the edge of the system, and use the array only when you **know** the ranges are small and dense.
