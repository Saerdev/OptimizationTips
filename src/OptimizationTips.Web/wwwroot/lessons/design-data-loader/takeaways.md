## Takeaways

- **Compare the loader to the step it feeds.** A linear model needs about a nanosecond per feature value. A hash lookup, a fresh array and two copies per value make the loader the bottleneck, and a faster model or a GPU won't help.
- **Resolve names once.** Feature names, column orders and types belong to the schema, read once when the dataset is built. In the loop a feature is an index.
- **Store a dataset as one buffer.** Row-major (or column-major) floats in a single array are compact, cache-friendly and free to slice; a list of objects with their own arrays or dictionaries is ten times bigger and scattered across the heap.
- **Shuffle indices, not data.** A permutation of `int`s is 4 bytes per sample, and batches become windows into it. The features never move.
- **Hand out views, not copies.** A span or an (offset, length) pair over the buffer is a batch that costs nothing to create. Copy only when the consumer really needs contiguous memory, into a buffer you reuse.
- **Then make the step a kernel.** Once loading is free, the step is the cost. Handing it raw buffers and processing several samples per pass, so each weight and gradient is loaded once for all of them, cuts the work per multiply-add without changing the order of any sum.
- **Views have lifetimes.** A reused batch or a span is valid until the producer moves on. Make that explicit in the API (`ReadOnlySpan`, comments, a reused object) so nobody keeps one by accident.

### What this design costs you

The level 1 design is more general: a `Sample` can hold anything, a dataset can be built from any source and filtered or appended like a list, every sample describes itself, and the dataset, the loader and the model are completely independent. That's why PyTorch's `Dataset`/`DataLoader` look the way they do: they have to serve images, text and graphs as well as tables.

The flat buffer is specific to fixed-width numeric samples, needs the whole dataset (or a memory map of it) up front, and makes ownership and lifetimes your problem. The level 4 kernel goes further: the model knows the buffer layout, and the code is `unsafe` pointer arithmetic that only a test against the simple version keeps honest. For heterogeneous data, for small datasets, or when the model is expensive enough that loading is a rounding error (a big neural network on a GPU with several loader workers), keep the general design.

### When *not* to bother

If the training step takes milliseconds per batch, the loader's microseconds don't matter: measure the step first. Prefer an existing columnar format (Arrow, Parquet, NumPy arrays, `TensorDataset` over one tensor) to inventing your own buffer layout. And don't remove the shuffle to make reading sequential; shuffling indices is cheap, and training on ordered data is a correctness problem, not a performance one. Once rows are contiguous spans, natively you could also run the gradient update on SIMD (System.Numerics vectors); this browser runtime doesn't speed that up, and the flat layout is what makes it possible at all.
