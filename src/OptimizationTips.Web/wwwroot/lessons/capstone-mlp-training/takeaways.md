## Takeaways

- **Abstractions have a per-call price, and tiny operations pay it most.** A tensor library, an autodiff graph and virtual layers cost about the same per operation whether the operation is a 4-element add or a 4,096-element matrix product. With small layers, the overhead is most of the time.
- **Allocation is work.** A new tensor per operation and `Grad = Grad + g` allocated over a gigabyte per training run. Allocate buffers once and update in place.
- **A fixed network doesn't need a graph per sample.** When the computation has the same shape every time, write the backward pass down (or record a tape once) instead of building and sorting objects for every sample.
- **Batch the work, not just the data.** Handing out samples in batches of 32 doesn't help if each sample is then processed alone. Accumulating a whole batch's gradients in registers and storing them once is where batching pays.
- **Loop order and register blocking still apply.** Walk weight rows in memory order, and keep blocks of independent results in local variables so every load is reused and the additions overlap.
- **Skip work that multiplies by zero.** ReLU zeroes about half of every hidden layer and of its gradient. Listing the non-zero positions once per batch and looping over those halves the multiply-adds, without changing a single bit of the result.
- **Exact equality is a choice.** Matching the original bit for bit means keeping every sum in the same order. It's a strong test while optimizing; in production, compare training curves and accuracy with a tolerance.

### When *not* to bother

If you can run Python or call a native library, use PyTorch, ONNX Runtime or TorchSharp: their kernels and memory planning already do all of this, and more. Hand-written training loops make sense for small, fixed models in constrained places (embedded devices, a browser, a plugin) where a framework isn't available. And if training takes a second once a night, it may be fast enough as it is.
