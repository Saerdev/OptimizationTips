### One number per pair

Since JavaScript can't use the pair itself as a key, we turn the pair into a **number** that's unique for every pair:

```js
function packKey(storeId, productId) {
  return (storeId - 1) * PRODUCT_COUNT + (productId - 1);
}
```

Think of a grid with one row per store and `PRODUCT_COUNT` (500) columns: the key is the cell number. Store 1 gets keys 0–499, store 2 gets 500–999, and so on. Two pairs can never collide, because `productId - 1` is always smaller than the row width.

Why this is faster:

- **No string.** A multiply and an add, done in registers. Nothing to allocate, nothing for the garbage collector.
- **Cheap hashing.** Small integers (up to about 2³⁰ in V8) are stored as "Smis", tagged integers that never touch the heap. Hashing one is a few arithmetic instructions, and comparing two keys is a single comparison.

| | Per sale |
|---|---|
| Level 1 | build a string, hash all its characters, compare them |
| Level 2 | multiply-add, hash one small integer |

### Other options

- **A Map of Maps:** `byStore.get(storeId).get(productId)`. No packing rules to get wrong, and it works when the IDs are large or not numbers. It's two lookups per sale, but each one is a cheap numeric lookup, so it still beats string keys comfortably.
- **Bigger IDs:** `a * width + b` stays exact as long as the result is below `Number.MAX_SAFE_INTEGER` (2⁵³), so it works for much larger IDs too. Beyond the Smi range the keys become heap numbers and get a bit slower, but still no strings.

### The catch

Packing needs a **fixed width**. If a product with ID 501 ever shows up, store 1 / product 501 becomes the same key as store 2 / product 1, and the numbers are silently wrong. Guard against it at the edge of the system, or use the Map of Maps.
