### The training step as a kernel

After level 3 the loader is close to free: per sample it reads one `int` from the permutation. What's left is the training step itself, 64 multiply-adds per sample (32 for the prediction, 32 for the gradient), and the bookkeeping around them. This level changes the *interface* between the data and the model so the step can be written as a tight kernel.

### The structure change

`TabularDataset` now exposes its two buffers (`Features`, `Labels`) and `Batch` exposes its window of the permutation as `ReadOnlySpan<int> Indices`. `LinearModel.TrainStep` no longer calls `batch.Row(s)` and `batch.Label(s)` per sample, each of which goes through the batch, the permutation and the dataset and builds a span. It pins the buffers once per batch and works with plain pointers: the row of sample `s` is `data + index[s] * n`.

### Four samples per pass

The level 3 step walks the 32 weights once per sample for the prediction and the 32 gradients once per sample for the update. Within a batch the weights don't change, so the four predictions of samples `s .. s+3` are independent. The kernel computes them together:

```csharp
float wf = w[f];
p0 += wf * x0[f];
p1 += wf * x1[f];
p2 += wf * x2[f];
p3 += wf * x3[f];
```

Each weight is loaded once and used four times, the loop counter and branch run once per four multiply-adds, and the four sums are independent, so the CPU overlaps them instead of waiting for one long chain of additions. The gradient loop gets the same treatment: `g[f]` is loaded once, receives the four samples' contributions, and is stored once, instead of four loads and four stores.

| Per batch of 64 | Level 3 | Level 4 |
|---|---|---|
| Passes over the weights | 64 | **16** |
| Passes over the gradient | 64 | **16** |
| Calls to `Row`, `Label` | 128 | **0** |
| Inner-loop steps (counter, compare, branch) | 4,096 | **1,024** |

This matters even more in the browser, where every call, span and loop step costs many times what it does natively, relative to the arithmetic.

### Still the same bits

Blocking only regroups work that was already independent. Each prediction still adds its features in order 0 to 31 starting from the bias. Each `g[f]`, the loss and the bias gradient still receive the samples' contributions in batch order. So every floating-point operation happens with the same operands in the same order as level 1, and the result is identical bit for bit. (Splitting *one* sum into several partial sums would also be faster, but it changes the rounding.)

### What it costs

The model now knows how the dataset is laid out: one row-major buffer, `FeatureCount` floats per row. That's the coupling levels 1 to 3 avoided, and it's why the kernel lives in one method behind the same `TrainStep(Batch)` signature. The code is longer, has an `unsafe` block, and needs a remainder loop for batches whose size isn't a multiple of four. Pointers also mean no safety net: a wrong index reads garbage instead of throwing. Write a kernel like this for the one loop that dominates the profile, keep the simple version next to it as the reference, and test that they agree.
