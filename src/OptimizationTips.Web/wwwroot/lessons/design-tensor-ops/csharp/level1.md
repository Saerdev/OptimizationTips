### The original: one operator, one tensor

`Tensor` is immutable. All its element-wise operators go through two small helpers: `Map(f)` applies a function to every element (`Data.Select(f).ToArray()`), and `Zip(other, f)` checks the shapes and combines two tensors element by element (`Data.Zip(other.Data, f).ToArray()`). Each operator is then one line: `a + b` is `a.Zip(b, (x, y) => x + y)`, `s * a` is `a.Map(x => s * x)`. `AdamW.Step` is the update rule written down literally, and `Training.Run` calls it for 10 steps, cycling through four mini-batch gradients.

There's nothing to criticise in a code review here. It's correct, it reads like the paper, adding an operator or an activation function is one line, and no step can accidentally overwrite a value another step still needs. Small hand-written tensor libraries look exactly like this.

### What one step executes

C# evaluates the expressions one operator at a time, and every operator is a complete pass over all *n* parameters:

| Line | Operators | New tensors |
|---|---|---|
| `m = Beta1 * m + OneMinusBeta1 * g` | `*`, `*`, `+` | 3 |
| `v = Beta2 * v + OneMinusBeta2 * (g * g)` | `*`, `*`, `*`, `+` | 4 |
| `mHat = m / c1`, `vHat = v / c2` | `/`, `/` | 2 |
| `step = mHat / (Sqrt(vHat) + eps) + wd * p` | `Sqrt`, `+`, `/`, `*`, `+` | 5 |
| `p - lr * step` | `*`, `-` | 2 |
| **Total per step** | **16 passes** | **16 × 1 MB** |

At the default size (250,000 parameters, 10 steps) that's **160 passes over a quarter of a million floats**, **40 million delegate calls**, and **160 arrays of 1 MB: 160 MB allocated** for a result that is itself 1 MB.

### Why each pass is expensive: the per-element machinery

The math in each pass is one multiply or add per element, which a modern core does in a fraction of a nanosecond. Around it, the generic helpers add work for every single element:

- a **delegate call** to the lambda, which the JIT can't inline, so the one-instruction operation becomes a call with its own setup;
- for `Map`, LINQ's `Select` iterator around the loop; for `Zip`, two **enumerators** stepped through interface calls (`MoveNext` and `Current` on each side) and a result buffer that LINQ fills without being told the final length up front.

That overhead is several times the cost of the arithmetic it wraps, and it's paid 16 times per element per step.

### Memory traffic and allocations

Every pass also reads one or two 1 MB arrays and writes a new one, and the runtime **zeroes** each new array first. Per step that's roughly 37 MB of reads and writes plus 16 MB of zeroing, while the actual inputs and outputs of an AdamW step (p, g, m, v in; p, m, v out) are **7 MB**.

A `float[250_000]` is far over the 85 KB threshold, so every temporary goes to the **large object heap**. Large objects are only reclaimed by full (generation 2) garbage collections, and 16 MB of garbage per step triggers them constantly. That's where the "gigabytes per minute" in the ticket comes from.

PyTorch has the same problem in eager mode, which is why tensors have in-place methods like `mul_` and `add_`, why its operators are hand-written loops in C++ rather than generic callbacks, and why `torch.optim.AdamW` has `foreach` and `fused` implementations.

> **Spot it in code review:** a chain of tensor or array operators inside a training loop or per-frame code, especially when each operator is built on a per-element callback (`Select`, `Zip`, `Func<float, float>`). Count the operators: each is one temporary the size of the data, one full pass over memory and one delegate call per element.

Press **Run** to see the timing, then move on to level 2.
