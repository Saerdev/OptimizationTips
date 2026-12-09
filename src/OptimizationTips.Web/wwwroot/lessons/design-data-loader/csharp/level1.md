### The original: Dataset, DataLoader, collate

`Data.cs` holds the pipeline. `TabularDataset` turns each input row into a `Sample` with a `Dictionary<string, float>` of features. `GetItem(index)` builds a feature vector in schema order by looking up each name. `DataLoader.Epoch()` shuffles `0..n-1` with Fisher–Yates, then for every 64 indices collects the items into a list and `Collate`s them into a new `float[64, 32]` and a label array. `Training.cs` has the `LinearModel` (predict, error, gradient, one step per batch) and `Trainer.Run`, which runs 4 epochs and records the mean squared error of each.

This mirrors PyTorch's design closely, and that design is popular for good reasons: datasets and loaders are interchangeable, samples can be anything (images, text, dictionaries of features), and the loader can add workers, prefetching and sampling strategies without the dataset changing.

### What one epoch does

At the default size (50,000 samples, 32 features, batches of 64):

| Step | Per epoch |
|---|---|
| `GetItem`: dictionary lookups by feature name | **1.6 million** |
| `GetItem`: new `float[32]` per sample | 50,000 arrays (7.6 MB) |
| `Collate`: list of items, new `float[64, 32]` and labels per batch | 782 batches (6.6 MB) |
| Copies of each feature value | 2 (dictionary → vector → batch) |
| **Training**: multiply-adds | 3.2 million |

A dictionary lookup hashes the string (`"days_since_order"` is 16 characters, all of them hashed), finds the bucket, and compares the key: 10–20 ns. The training step uses each value in two multiply-adds: about one nanosecond. Before the model sees a number, the loader has spent more than ten times as long fetching it.

### And the dataset itself

Building the dataset creates 50,000 dictionaries with 32 entries each. A `Dictionary<string, float>` stores, per entry, the key reference, the value, the hash code and a next-index (24 bytes), plus a bucket array: about **1 KB per sample** to hold 128 bytes of floats. The whole dataset is over 55 MB scattered across the heap, so every `GetItem` also misses the cache for the sample, its dictionary and its arrays. And the strings in all 50,000 dictionaries are the same 32 names.

The allocations add up to about 15 MB per epoch of short-lived arrays, on top of the 55 MB that live for the whole run, so every garbage collection has a large heap to check.

PyTorch hides much of this cost on a GPU job by running the loader in worker processes, but the work is the same, and it's often why "the GPU is underused".

> **Spot it in code review:** a lookup by name, a `new` array or a copy *per sample* inside the training or scoring loop. Anything about the schema (names, column order, types) should be resolved once, before the loop.

Press **Run** to see the timing, then move on to level 2.
