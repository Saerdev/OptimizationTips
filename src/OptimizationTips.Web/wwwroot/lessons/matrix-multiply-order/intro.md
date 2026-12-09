## The ticket

> **INFER-208:** Our C# inference service for the small on-device language model takes forever per request. The profiler shows 90% of the time in `Multiply`. It's three nested loops; how can that be slow?

The service runs a small transformer. Every layer ends with a feed-forward block, and its first step is a **matrix multiply**: a batch of token embeddings (one row of 1,024 numbers per token) times a weight matrix of 1,024 × 4,096. A batch of 32 tokens means 32 × 1,024 × 4,096 = **134 million** multiply-adds, for one layer.

The multiply was written straight from the definition every one of us learned at school: output `C[i, j]` is the dot product of row `i` of A with column `j` of B. Two `double[,]` arrays, three loops, `i`, `j`, `k`, the innermost one adding up `a[i, k] * b[k, j]`. It's correct, and it's the version in every textbook.

In Python nobody writes this loop: `x @ W` in NumPy or PyTorch hands it to a **BLAS** library (OpenBLAS, MKL, Apple Accelerate), which runs the same arithmetic several dozen times faster on one core. This lesson is about where that factor comes from. The number of operations never changes; what changes is the **order** we touch memory in.

### What you'll learn

- How the CPU reads memory (cache lines, strides) and why walking a matrix down its columns is slow
- Why swapping two loops (i-j-k to i-k-j) gives the same answer several times faster
- What indexing a `[,]` array costs per access, and how to walk its rows as spans instead
- Register blocking and packing: reusing every loaded number several times, the way BLAS kernels do
- How quantized (small whole-number) weights let one integer multiply do the work of four
- Why you should call a library instead of writing your own
