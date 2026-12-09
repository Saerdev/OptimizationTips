## The ticket

> **ML-208:** Profiling the fine-tuning job: the optimizer step takes longer than the backward pass for some layers, and the process allocates gigabytes per minute. Can someone look at our `Tensor` class before we blame the hardware?

The team's training code runs on a small in-house tensor library. A `Tensor` is a flat buffer of floats, and it overloads `+`, `-`, `*` and `/` so that formulas read like the paper. Every operator is one line on top of two generic LINQ helpers, `Map` and `Zip`. The optimizer is AdamW (Adam with decoupled weight decay, the default for training transformers), written as six lines, one per equation:

```csharp
m = Beta1 * m + OneMinusBeta1 * g;
v = Beta2 * v + OneMinusBeta2 * (g * g);
var mHat = m / (1f - MathF.Pow(Beta1, t));
var vHat = v / (1f - MathF.Pow(Beta2, t));
var step = mHat / (Tensor.Sqrt(vHat) + Epsilon) + WeightDecay * p;
return p - LearningRate * step;
```

This is exactly how NumPy code looks, and how PyTorch code looks when you write an optimizer by hand. Every operator is pure: it never changes its inputs and returns a new tensor. That makes the code easy to test and impossible to get wrong by aliasing.

It was fine on the toy model. The model now has a quarter of a million parameters per layer group, and each of those innocent operators is a full pass over a quarter of a million floats with a delegate call per element, plus a brand new 1 MB array. The arithmetic is cheap; what you're paying for is **per-element overhead**, **memory traffic** and **allocations**, and that is the whole reason deep learning frameworks *fuse* kernels.

### What you'll learn

- What an operator-overloaded tensor expression really executes: one pass and one temporary per operator
- Why generic per-element callbacks (`Select`, `Zip`, `Func<float, float>`) cost far more than the math they wrap, and why element-wise math is otherwise limited by memory, not arithmetic
- In-place (`out=`) operations and preallocated scratch buffers
- Kernel fusion: one loop that reads each element once, the idea behind `torch.compile`, XLA and fused optimizers
