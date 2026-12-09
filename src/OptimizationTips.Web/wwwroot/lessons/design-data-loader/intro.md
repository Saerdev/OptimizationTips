## The ticket

> **ML-277:** The churn model retrains every hour now, and the GPU box sits at 5% utilisation while the job runs. Profiling says the training step is fast; we spend almost all our time in `DataLoader`. Can we feed the model faster?

The training pipeline follows the PyTorch recipe that everyone on the team learned first. A `TabularDataset` holds one `Sample` per customer, with the features in a `Dictionary<string, float>` so they can be looked up by name and the column order of the feature store never matters. `GetItem(i)` returns sample *i* as a feature vector, like `Dataset.__getitem__`. A `DataLoader` shuffles the indices every epoch, asks the dataset for 64 samples, and *collates* them into a batch matrix, like `default_collate`. The model is a plain linear regression with mini-batch gradient descent.

It's a design with real advantages. Each piece has one job, the dataset doesn't know about batching, the loader doesn't know about features, and a sample is self-describing. It also does a surprising amount of work per number: every feature value is looked up in a hash table, copied into a fresh array, copied again into a fresh batch matrix, and only then multiplied by a weight, once.

With 50,000 customers, 32 features and 4 epochs, the model performs about 13 million multiply-adds. The loader does about 6 million hash lookups and allocates around a hundred megabytes to deliver them.

### What you'll learn

- What a per-sample `GetItem` and a per-batch collate cost compared to the training step they feed
- Why looking features up by name belongs at load time, not in the training loop
- Storing a dataset as one contiguous buffer, the way NumPy arrays, Arrow and memory-mapped files do
- Shuffling an index array instead of the data, and handing out batches as views (no copies)
- Writing the training step as a kernel that handles four samples per pass over the weights, with the same result bit for bit
- When you still need a copy (a contiguous batch for a GPU transfer) and how to make that one copy cheap
