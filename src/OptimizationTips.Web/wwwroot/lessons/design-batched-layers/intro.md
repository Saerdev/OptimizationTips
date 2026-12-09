## The ticket

> **ML-255:** The nightly re-scoring job (every scanned form in the archive goes through the digit classifier again after each model update) now takes longer than the night. The model is tiny. Why is inference this slow?

The classifier is a small fully connected network: a 28×28 grey-scale scan of one digit (784 values) goes through `Dense(784→128)`, ReLU, `Dense(128→128)`, ReLU and `Dense(128→10)`, producing one score per digit. It was written the way Keras and `torch.nn` teach you to think about models: an `ILayer` interface with `float[] Forward(IReadOnlyList<float> input)`, a `Dense` and a `Relu` that implement it, and a `Sequential` that chains them. Every layer can be unit-tested on its own, and the online service calls `model.Forward(sample)` for each request.

The batch job reuses the same code: a loop over the archive, one `Forward` per sample. That's the natural thing to do, and the arithmetic is small (about 118,000 multiply-adds per scan). But a modern CPU can do several multiply-adds per nanosecond, and this loop needs about 2 ns for each one.

The reason isn't the allocations. It's an interface call hidden in every multiply-add, and the *shape* of the work: one sample at a time, every dot product is a single chain of operations that can't start until the previous one finishes. Every framework scores in batches for exactly this reason, on CPUs and even more so on GPUs. And the loop does all of its arithmetic, even though most of a scan is blank paper and a ReLU zeroes about half of what it sees.

### What you'll learn

- Why an interface type in an inner loop costs a call per element, and how a batch type moves it out
- Why a dot product computed alone is limited by latency, not by how much arithmetic the CPU can do
- Batching: one weight load shared by many samples, and many independent sums the CPU can overlap
- Skipping zeros: turning the loop around so it is driven by the nonzero inputs, with each input feeding 16 sums, and the scores still bit-for-bit identical
- What a batch API costs you: latency for single requests, buffer ownership, a less obvious interface
