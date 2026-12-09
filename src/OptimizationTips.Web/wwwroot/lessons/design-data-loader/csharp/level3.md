### One buffer, and batches as views

The structure change: **the dataset is one array.** `TabularDataset` stores every feature of every sample in a single row-major `float[]`, sample *i*'s features at `i * FeatureCount` to `i * FeatureCount + 31`, and the labels in a second array. There are no `Sample` objects anymore; `Row(i)` returns a `ReadOnlySpan<float>` over the right 32 floats. This is the layout of a NumPy array, an Arrow record batch or a memory-mapped training file.

Then the batch stops being data. Shuffling permutes an `int[] order` of sample indices (the features never move), and a `Batch` is just a **view**: the dataset, the permutation and a window `[start, start + Count)` into it.

```csharp
public ReadOnlySpan<float> Row(int k) => dataset.Row(order[start + k]);
```

The loader reuses one `Batch` object and moves its window, so an epoch allocates two small objects: its iterator and the view. `LinearModel.TrainStep` takes the view and reads each row in place. The gradient buffer is allocated once and cleared each step instead of being a new `float[32]` per batch. And since a row is now a contiguous span, slicing it to the weights' length (`batch.Row(s)[..w.Length]`) tells the JIT that `x`, `w` and `g` are the same size, so the prediction and gradient loops run with no bounds checks, straight down 128 bytes of memory. Compare level 1, where every `x[s, f]` on a `float[,]` checks two indices and computes a 2D offset.

### Same answer, bit for bit

The permutation is produced by the same Fisher–Yates loop with the same seeded `Random`, the batches contain the same samples in the same order, and every multiply and add in the training step happens in the same sequence. The losses and weights match level 1 exactly.

### The numbers

| Per epoch | Level 1 | Level 2 | Level 3 |
|---|---|---|---|
| Hash lookups | 1.6 million | 0 | 0 |
| Objects allocated | ≈ 55,000 | ≈ 5,500 | **2** (iterator, view) |
| Copies of each value | 2 | 1 | **0** |
| Dataset size in memory | ≈ 55 MB | ≈ 10 MB | **6.4 MB** |

The dataset is now smaller than the CPU's cache on many machines, and every row is 128 contiguous bytes: two cache lines, fetched once, with no pointers to follow. The loader's work per sample is reading one `int` from the permutation.

### What it costs

Views come with lifetime rules. A `Batch` is only valid until the loader moves on, and a `ReadOnlySpan` can't be stored, so code that wants to keep a batch (to log it, to queue it for another thread) has to copy it, explicitly. The dataset is no longer a list of objects you can filter, append to or inspect in the debugger. And the whole dataset has to be in one buffer: fine at 6 MB, but a 200 GB dataset needs a memory-mapped file or sharding.

When the batch has to go to a GPU, you do need it contiguous: gather the 64 rows into one reused, pinned buffer (one copy, no allocation) and transfer that. Frameworks do exactly this with `pin_memory=True` and a fixed set of buffers, and Arrow-based loaders skip even that when the data is stored pre-shuffled.
