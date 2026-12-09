### Write into buffers you already own, with plain loops

Two things change together. First, **the caller owns the output**: instead of returning a new tensor, every operation takes an `into` tensor and writes there, like NumPy's `np.multiply(a, b, out=c)` or PyTorch's in-place `m.mul_(beta1)`. The `into` tensor may be one of the inputs, so `m` and `v` are updated where they live:

```csharp
Tensor.Multiply(m, Beta1, into: m);
Tensor.AddScaled(m, g, OneMinusBeta1, into: m);   // m = b1*m + (1-b1)*g
```

Second, each operation is its **own plain `for` loop** over the arrays (`r[i] = x[i] * s`) instead of a LINQ call with a lambda. The JIT sees the whole operation, so there's no delegate call, no enumerator and no growing result buffer per element: the loop body is a load, one instruction and a store.

`AdamW` now keeps two scratch tensors, `update` and `denominator`, allocated once in its constructor. mHat goes into `update`, vHat into `denominator`, and the later steps keep overwriting them. Two operations got slightly bigger names on the way (`AddScaled`, `AddSquareScaled`, PyTorch's `add(alpha=)` and `addcmul`), which saves a pass and a temporary for `g * g`.

The arithmetic is exactly the same: `m[i] * Beta1` equals `Beta1 * m[i]`, and the operations happen in the same order, so the parameters come out identical to the last bit.

### What it buys

| | Level 1 | Level 2 |
|---|---|---|
| Passes per step | 16 | 12 |
| Delegate calls per step | 4 million | **0** |
| Allocations per step | 16 × 1 MB | **0** |
| Memory moved per step | ≈ 53 MB (with zeroing) | ≈ 29 MB |

The checker measures level 2 at roughly **13–14x** faster than level 1. Most of that is the per-element machinery disappearing; the rest is no allocations (so no zeroing, no large object heap and no garbage collections during training) and the four saved passes.

### What it costs

The code no longer reads like the formula, and you've lost the one-line operators: a new operation is now a new method with its own loop. You have to know which buffer holds what at each line (`denominator` is vHat, then its square root, then the square root plus epsilon), and aliasing is now your problem: if one step wrote into a tensor a later step still needed, you'd get a wrong answer and no error. Frameworks guard against this with version counters on tensors; we only have discipline and comments.

### What's left

It's still **12 full passes** over memory. Each loop reads an element, does one tiny operation and writes it back, and the next loop reads it again. The CPU spends its time waiting for data it just had.
