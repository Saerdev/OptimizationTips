### Fuse the step into one kernel

Look at what the 12 passes have in common: every one of them is **element-wise**. The new `m[i]` depends only on `m[i]` and `g[i]`; the new `p[i]` depends only on `p[i]`, `m[i]` and `v[i]`. Nothing ever needs a neighbouring element. So instead of 12 loops that each do one operation for every element, we can write **one loop that does all the operations for each element**:

```csharp
for (int i = 0; i < p.Length; i++)
{
    float gi = g[i];
    float mi = m[i] * beta1 + gi * oneMinusBeta1;
    float vi = v[i] * beta2 + gi * gi * oneMinusBeta2;
    m[i] = mi;
    v[i] = vi;
    float mHat = mi / correction1;
    float vHat = vi / correction2;
    p[i] = p[i] - lr * (mHat / (MathF.Sqrt(vHat) + epsilon) + weightDecay * p[i]);
}
```

That's a **fused kernel**. The intermediate values (`mi`, `mHat`, the denominator) live in CPU registers for a few nanoseconds instead of in 1 MB arrays. The structure changes with it: `Tensor` shrinks to a named buffer, the math moves into `Kernels.AdamWUpdate`, and `AdamW` just computes the two bias corrections and calls it. The scratch tensors are gone.

The operations and their order per element are unchanged, so the result is still bit-for-bit identical. (That's the nice thing about element-wise fusion: it doesn't reorder any additions.)

### Memory traffic

| | Passes per step | Memory moved per step |
|---|---|---|
| Level 1 | 16 (plus 4 million delegate calls) | ≈ 53 MB |
| Level 2 | 12 | ≈ 29 MB |
| Level 3 | **1** | **7 MB** (read p, g, m, v; write p, m, v) |

7 MB is the minimum any AdamW implementation has to move. This is exactly why deep learning frameworks fuse kernels: on a GPU the arithmetic is even cheaper relative to memory than on a CPU, and launching a kernel per operator costs microseconds on top. `torch.compile`, XLA and TVM spend most of their effort finding chains of element-wise operations like this one and generating a single kernel for them; `torch.optim.AdamW(fused=True)` is a hand-written version of this loop.

### What it costs

The kernel is specific to AdamW. Want a different optimizer, or gradient clipping inside the step? You write (or generate) another kernel, while level 1 composed any formula from a handful of operators. That's the trade every framework makes: keep the composable operators for writing models, and fuse behind the scenes.

### Where the time goes now

| | Per step (250,000 parameters) |
|---|---|
| Level 1: 16 LINQ operators, 16 new tensors | ≈ 15 ms |
| Level 2: 12 in-place loops | ≈ 1.1 ms |
| Level 3: one fused loop | ≈ 0.6 ms |

Level 3 is over 20 times faster than the original, with the same bits. What's left per element is the arithmetic itself: two divisions, a square root and a third division, each of which takes several cycles. Frameworks shave that further by folding the per-step constants (one division by `c1` becomes a multiply by a precomputed `lr / c1`), but that changes the last bits of the result, so it's a deliberate numerical choice, not a free refactor.
