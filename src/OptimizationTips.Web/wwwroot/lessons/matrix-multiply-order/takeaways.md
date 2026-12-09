## Takeaways

- **The order you touch memory in matters as much as how much work you do.** All four levels do the same 134 million multiply-adds and get the same answer; the fastest is about 18–22× faster than the slowest natively.
- **Memory arrives in 64-byte cache lines.** A stride of 8 bytes uses every byte of every line and lets the prefetcher run ahead. A stride of kilobytes uses one value per line and waits for each one.
- **In row-major arrays, the last index should change fastest.** C#, C and NumPy (by default) are row-major. If your inner loop runs down a column, reorder the loops (i-k-j for matrix multiply) or transpose the data once.
- **A `[,]` index is not free.** Every `a[i, k]` checks two bounds and multiplies to find the address. In a hot loop, fetch the row once (a `Span<double>` over it, or a jagged row) and index that. In the browser's interpreter this matters more than the loop order does.
- **Count memory operations per multiply-add.** Level 2 does three for each one. A 4 × 4 block of results kept in registers does 8 loads for 16 multiply-adds and no stores at all.
- **Pack data into the order the hot loop reads it.** Copying a scattered strip into a contiguous buffer once costs one pass. The kernel then reads it a thousand times as a plain forward stream.
- **Narrow data can do more per instruction.** Quantized weights are small whole numbers, so four of them fit in one 64-bit integer and one multiply updates four outputs (in chunks short enough that no lane overflows). Check the assumption at run time and fall back when it doesn't hold.
- **For a real matrix multiply, call BLAS.** NumPy, PyTorch and ONNX Runtime do, and those kernels are tuned per CPU far beyond what's sensible to hand-write.

### When *not* to bother

For small matrices (a few hundred numbers on a side), everything fits in cache and the textbook loop is fine. If a library is available, use it rather than tuning your own kernel; the gains in levels 3 and 4 are ones BLAS already has, plus SIMD (System.Numerics vectors natively), which this browser runtime runs slower than scalar code. And blocking, packing and lane tricks make code much harder to read and to change: reach for them only when a profiler says this loop is the bottleneck and no library covers it.
