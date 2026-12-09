### Give the layers a batch

The structure change is in the interface: `ILayer.Forward` now takes and returns a `Matrix`, a concrete class around one `float[]` with one row per sample, and `Inference.Predict` feeds the model 64 samples at a time. Each layer allocates its output matrix **once**, sized for the largest batch, and returns the same object on every call (the caller must use it before the next call overwrites it).

With a batch in hand, `Dense` can rearrange its loops. For each output `o` it walks the weight row once per **four samples**, keeping four independent sums:

```csharp
float wi = row[i];
sum0 = MathF.FusedMultiplyAdd(wi, x0[i], sum0);
sum1 = MathF.FusedMultiplyAdd(wi, x1[i], sum1);
sum2 = MathF.FusedMultiplyAdd(wi, x2[i], sum2);
sum3 = MathF.FusedMultiplyAdd(wi, x3[i], sum3);
```

Three things improve:

- **No interface call per value.** `x0[i]` is a plain array load (through a span) that the JIT inlines; the only interface calls left are one `Forward` per layer per batch of 64. The generality moved to where it's cheap: a batch is still easy to build from any source, once, outside the hot loop.
- **Four chains instead of one.** The four sums don't depend on each other, so the CPU runs their multiply-adds overlapped: while `sum0`'s step is in flight, `sum1`, `sum2` and `sum3` start theirs. Each chain is just as long as before, but four of them finish in about the time one did.
- **Each weight is loaded once per four samples**, and the weight row (at most about 3 KB) stays in the L1 cache while the whole batch goes through it.

### Same answer, bit for bit

Each sample's dot product is still added up in exactly the same order, `i = 0, 1, 2, ...`, with the same fused operation, so every score matches level 1 to the last bit. Only the *interleaving* of different samples' work changed. That's the general rule for batching without changing results: reorder *across* independent computations, never *within* one.

### What it costs

The interface is less obvious: `Forward` returns a buffer the layer owns, valid only until its next call, which is the kind of contract that causes bugs when someone keeps a reference. A single online request now has to be wrapped in a batch of one. And `Dense` has a main loop plus a remainder loop for the last 1–3 samples, which must compute the same thing.

### What's left

Level 2 is about 10× faster than level 1, but it does exactly the same arithmetic: 118 million multiply-adds, roughly three quarters of them multiplying a blank pixel or a ReLU's zero. And each value of `x0` to `x3` is still loaded for one multiply-add only. Level 3 turns the loop around so that it can skip the zeros, and so that every value it loads feeds many sums.
