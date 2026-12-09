### The original: one sample through one layer at a time

`Layers.cs` has the `ILayer` interface and two layers. `Dense` stores its weights as one row of `In` floats per output and computes each output as a dot product of its row with the input, plus a bias. `Relu` replaces negative values with zero. Both return a new array. `Network.cs` has `Sequential`, which feeds each layer's output to the next, and `Inference.Predict`, which loops over the samples and calls `model.Forward(sample)` for each one.

Layers take an `IReadOnlyList<float>`, the textbook advice for a parameter: accept the most general type you can. A caller can pass an array, a `List<float>`, or, as `Predict` does, an `ArraySegment<float>` that views one sample inside the big feature array without copying it. The dot product uses `MathF.FusedMultiplyAdd(w, x, sum)`: it computes `sum + w·x` with a single rounding, which is both more accurate and how every BLAS library and GPU does it. Small classes, one responsibility each, easy to test, easy to add a layer type.

### Counting the work

| Layer | Multiply-adds per sample |
|---|---|
| Dense 784 → 128 | 100,352 |
| Dense 128 → 128 | 16,384 |
| Dense 128 → 10 | 1,280 |
| **Total** | **118,016** |

At the default size that's 1,000 × 118,016 ≈ **118 million** multiply-adds. Level 1 takes about 240 ms for them: about *2 ns each*, several times what the arithmetic needs. The allocations (six small arrays per sample) are a rounding error next to that. The time goes on two things in the inner loop.

### Cost 1: an interface call per value

```csharp
for (int i = 0; i < inputs; i++)
    sum = MathF.FusedMultiplyAdd(w[row + i], input[i], sum);
```

`input` is an `IReadOnlyList<float>`, so `input[i]` isn't a memory load: it's a call through the interface to the indexer of whatever object is behind it, which then checks `i` and loads the value. The JIT can't inline it, because it can't know at compile time whether `input` is an array, a list or a segment. That's 118,016 interface calls per sample, one per multiply-add. The flexible parameter type was chosen for the caller's convenience, and the cost lands on the hottest loop in the program.

### Cost 2: one long chain

Every iteration needs the `sum` from the previous one. A fused multiply-add takes 3 to 5 cycles from start to result (its *latency*), so a 784-input dot product is a chain of 784 steps, each waiting for the one before. Meanwhile the CPU could *start* two multiply-adds every cycle (its *throughput*). Nothing about the math requires the chain: the 128 outputs of a layer are independent, and so are the 1,000 samples. The single-sample interface hides that independence from the code that does the work.

### And the rest

Every sample walks all three weight matrices (about 470 KB), so the whole model is read 1,000 times. It fits in the L2 cache of a desktop CPU here; with real model sizes it wouldn't. And about three quarters of every scan is blank paper, so most of the 784 inputs are exactly 0. Level 1 multiplies by every one of them.

> **Spot it in code review:** a model, a pricing rule or any per-item computation called in a loop over thousands of items, when the item type could just as well be a batch. An interface type (`IReadOnlyList<T>`, `IEnumerable<T>`) indexed inside an inner loop. The inner loop is a reduction (`sum += ...`) with one accumulator.

Press **Run** to see the timing, then move on to level 2.
