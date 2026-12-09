### Resolve the schema once: features by position

The structure change is in `Sample`: instead of a dictionary, it holds a `float[]` in **schema order**, the order of `FeatureNames`. The names are used once, when the dataset is built, to decide which column goes where; after that a feature is an index. `GetItem` returns the sample's own array instead of building a new one, so its contract changes: callers must treat it as read-only.

Everything else is unchanged. The loader still shuffles, still collects items into a list, and `Collate` still copies them into a new `float[64, 32]` per batch. The model and the training loop are identical.

### What it buys

| Per epoch | Level 1 | Level 2 |
|---|---|---|
| Dictionary lookups | 1.6 million | **0** |
| New feature arrays from `GetItem` | 50,000 | **0** |
| Copies of each value | 2 | 1 (into the batch) |
| Memory per sample in the dataset | ≈ 1 KB | ≈ 200 bytes |

This is by far the biggest single step. A position is the cheapest possible "lookup": the index *is* the address. That's why every columnar format (Parquet, Arrow, NumPy structured arrays, pandas) stores a schema once and the values by position.

### What it costs

The sample is no longer self-describing: `Features[7]` means something only together with `FeatureNames`. If two datasets have their columns in a different order, someone has to reorder them, and a bug there silently trains on the wrong features. Keep the schema next to the data and check it when datasets are combined.

### What's left

Each batch is still assembled by **copying**: 64 samples, each its own `float[]` somewhere on the heap, copied one value at a time into a new two-dimensional array, which the training step then reads with two-dimensional indexing (`x[s, f]`, with bounds checks on both dimensions). The new arrays are garbage one step later. And a `Sample` is two objects (the sample and its array), reached through a `List`, in shuffled order: three pointer hops before the first feature.
