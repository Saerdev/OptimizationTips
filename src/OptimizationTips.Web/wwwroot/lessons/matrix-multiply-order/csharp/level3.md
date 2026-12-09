### A block of C in registers

Level 2 does three memory operations for every multiply-add. The fix is to compute a small **block** of C at once and keep it in local variables, which the JIT puts in CPU registers. This is called **register blocking**, and it's the heart of every BLAS kernel.

The kernel computes a **4 × 4 block** of C: rows `i0..i0+3`, columns `j0..j0+3`. For each `k` it loads 4 numbers of A (column `k` of those 4 rows) and 4 numbers of B (row `k`, those 4 columns), then does all **16** multiply-adds between them:

```csharp
double b0 = y[0], b1 = y[1], b2 = y[2], b3 = y[3];
double v = x[0];
c00 += v * b0; c01 += v * b1; c02 += v * b2; c03 += v * b3;
v = x[1];
c10 += v * b0; c11 += v * b1; c12 += v * b2; c13 += v * b3;
// ... rows 2 and 3
```

| | Loads per step | Stores per step | Multiply-adds per step |
|---|---|---|---|
| Level 2 | 2 | 1 | 1 |
| Level 3 | 8 | 0 | 16 |

C is written once at the end, 16 values after 1,024 steps. Each number of A is reused for 4 outputs, and each number of B for 4. The 16 sums are also independent, so the CPU overlaps their additions instead of waiting on one long chain.

### Packing: make the kernel's reads contiguous

The kernel wants column `k` of 4 rows of A side by side, and 4 neighbouring values from every row of B. Neither is how the data is laid out, so we copy each into the order the kernel reads it. This is **packing**:

- **A** is packed once: for each block of 4 rows, the 4 values for `k = 0`, then the 4 for `k = 1`, and so on.
- **B** is packed one **strip** at a time: 4 columns, all 1,024 rows, into a 32 KB buffer. All 8 blocks of rows (at 32 tokens) then reuse that strip while it sits in the L1 cache.

The copies cost one pass over A and one over B. The kernel reads them 1,024 times more than that. BLAS libraries pack the same way; their `gemm` "copy" routines do nothing else.

`fixed (double* pb = b)` works on a `[,]` array too. It gives a pointer to `[0, 0]`, and row `k` starts at `pb + k * m`, so packing reads the matrices without any `[,]` indexing. The kernel walks the packed buffers with **pointers** (`double* x, y`). Two forward-moving pointers and an end mark, with no row lookups or bounds checks. It lives in its own small method, so the JIT has all the registers for its 16 sums plus 8 loaded values.

### The result

About **20–22 ms**, 1.6–1.8× faster than level 2: about 0.16 ns per multiply-add. Each step now costs about as much as its arithmetic. 16 multiplies and 16 adds per step is roughly what one core can finish in scalar code. To go faster, each instruction has to do more work.

### What's left

Every multiply still produces one output. Level 4 uses something we know about the numbers to make one integer multiply produce four.
