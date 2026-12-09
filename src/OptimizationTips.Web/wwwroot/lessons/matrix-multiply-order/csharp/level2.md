### Swap two loops: i-k-j

Matrix multiply has three loops, and they can run in any of six orders: each output still receives the same products. So pick the order that walks memory the way it's laid out. Move `k` out of the innermost position and put `j` there:

```csharp
for (int k = 0; k < inner; k++)
{
    double aik = rowA[k];
    ReadOnlySpan<double> rowB = Row(b, k);
    for (int j = 0; j < rowC.Length; j++)
        rowC[j] += aik * rowB[j];
}
```

Read it as: "take one number of A, multiply it with a whole row of B, and add that into the whole row of C". Instead of finishing one output at a time, every output in row `i` grows a little with each `k`.

### Hold the row, not the matrix

The second change is how we index. A `double[,]` is one block of memory, row after row, so row `k` is just the 4,096 doubles that start at `[k, 0]`. `MemoryMarshal.CreateSpan(ref b[k, 0], m)` gives us a `Span<double>` over exactly those values. It's a view, not a copy. Indexing a span is one bounds check and one load, and in a loop like `j < rowC.Length` the JIT removes even that check. The `[,]` bookkeeping (two checks and a multiply) now happens once per row instead of once per multiply-add.

Jagged arrays (`double[][]`) get the same effect: `var rowB = b[k];` outside the inner loop. What matters is fetching the row once and then walking a plain one-dimensional view of it.

### What changed in memory

| | Inner loop reads | Stride |
|---|---|---|
| Level 1 (i-j-k) | a row of A, a column of B | 8 bytes, 32 KB |
| Level 2 (i-k-j) | a row of B, a row of C | 8 bytes, 8 bytes |

Now every cache line we fetch is used completely, 8 doubles out of 8, and the prefetcher sees two clean forward streams and runs ahead of us. `a[i, k]` and the start of row `k` are worked out once per row of B, not once per multiply. The row of C (4,096 doubles, 32 KB) stays in the L1 cache for the whole `k` loop.

There's a second, less obvious win. In level 1 each addition waited for the previous one (`sum += ...` is one long chain), so the CPU could only start the next addition when the last one finished. In level 2 the additions go to different elements of `rowC`, so they're independent and the CPU overlaps many of them.

The result: about **32–37 ms** instead of 260–290 ms natively, roughly **8× faster** for exactly the same arithmetic and the same answer. That's about 0.26 ns per multiply-add. Natively, most of that gain is the loop order. In the browser, the order matters much less, because each multiply-add costs about the same number of interpreted instructions wherever its data comes from. There, the gain comes from dropping the `[,]` indexing.

### Why the order matters (and where it doesn't)

C# arrays (and NumPy's default, and C) are **row-major**: a row is contiguous, and the next row comes after it. Fortran, MATLAB, R and the BLAS interface were designed **column-major**, which is why NumPy has both `order='C'` and `order='F'`, and why `x.T` is free in NumPy (it just swaps the strides) but walking the transposed array is slow. In PyTorch, `.contiguous()` exists precisely to copy a tensor into the order its kernels like to walk.

For small matrices that fit in cache, the order barely matters. It matters as soon as one row of the matrix you walk down is bigger than a few kilobytes, which in ML is almost always.

### What's left

Look at what one step of the inner loop does: it loads `rowC[j]`, loads `rowB[j]`, multiplies, adds, and stores `rowC[j]` back. Three memory operations for one multiply-add, and the whole of B (32 MB) streams past once for every row of A. The arithmetic is the cheap part. Level 3 keeps results in registers so each loaded number is used several times.
