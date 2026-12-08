### The packed key is already an array index

Level 2's keys are numbers from 0 to 9,999, and almost all of them get used. When the keys are small, dense integers, a `Map` is doing work we don't need. Use the key as an index:

```js
const unitsSold = new Int32Array(STORE_COUNT * PRODUCT_COUNT);   // 10,000 counters, 40 KB
const index = (sale.storeId - 1) * width + (sale.productId - 1);
unitsSold[index] += sale.quantity;
```

This is the standard way to store a 2D grid: one flat array, row after row, indexed by `row * width + column`.

`Int32Array` is a **typed array**: one contiguous block of raw 32-bit integers, all starting at `0`. Unlike a regular array it never has holes, never changes element type, and never stores a boxed number, so the engine can read and write it with a single machine instruction. No hashing, no entry lookup, no `?? 0` for missing keys. The whole table fits in the CPU's fastest cache.

| | Per sale |
|---|---|
| Level 1 | build a string, hash and compare it, twice |
| Level 2 | multiply-add, hash a small integer, twice |
| Level 3 | multiply-add, one array read and write |

Same answer as level 1, a small fraction of the time. Press **Benchmark** to compare all three.

### Know when this trick is wrong

The array is sized by the **whole key space**, not by the number of pairs you actually see. 20 × 500 is tiny; 5,000 stores × 2,000,000 products would be 10 billion slots, almost all empty, and that's a job for a `Map` (level 2). Typed arrays also fail quietly: a write past the end is ignored, and an `Int32Array` wraps around on overflow. Use it only when you **know** the ranges are small and dense, and validate IDs before they get here.
