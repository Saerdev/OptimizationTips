### Skip the zeros, and use every load many times

Level 2 still multiplies by every input, and about three quarters of them are 0: blank paper in the scan (about 600 of its 784 pixels), and the outputs a ReLU clamped (about half of each hidden layer). A zero adds nothing to a dot product, so the fastest multiply-add is the one you never do. Three structure changes make that possible:

- **A `Batch` lists its nonzeros.** Next to the row-major `Data`, each row keeps `Index` and `Value`: the columns that aren't 0 and their values, in order, and `Count` says how many. `ListNonzeros` builds the list without a branch per value: it always writes the next slot and only advances when the value isn't 0, so random zero patterns cost no mispredictions.
- **ReLU is part of `Dense`**, like `Dense(128, activation="relu")` in Keras. The layer clamps its output while it's still in cache and builds the list for the next layer. The model is three layers instead of five, and two passes over the activations are gone.
- **The weights are stored input-major, in tiles of 16 outputs.** `packed[(t * In + i) * 16 + j]` is the weight from input `i` to output `16t + j`, so the 16 weights one input contributes to a tile are neighbours.

The last change is what lets the loop skip anything. Level 2's loop is driven by the outputs: for output `o`, walk *all* its inputs. To skip an input, the loop has to be driven by the inputs instead: for each **nonzero** input, add its contribution to 16 outputs at once, keeping 16 running sums:

```csharp
for (int k = 0; k < index.Length; k++)
{
    float v = value[k];                          // one nonzero input
    var w = tile.Slice(index[k] * Tile, Tile);   // its 16 weights, side by side
    a0 = MathF.FusedMultiplyAdd(w[0], v, a0);
    a1 = MathF.FusedMultiplyAdd(w[1], v, a1);
    ...
    a15 = MathF.FusedMultiplyAdd(w[15], v, a15);
}
```

That loop also fixes level 2's other weakness. Each input value is loaded once and used 16 times, and the 16 sums are independent, so there is always another multiply-add ready while earlier ones are in flight: four times as many chains as level 2. Batching still matters: a tile's weights (16 × 784 floats, 50 KB) are used for all 64 samples of the batch before the next tile is touched.

The kernel walks raw pointers, pinned once per call with `fixed`: the inner loop has no bounds checks, no calls and no allocations, just the index and value loads, an address calculation and 16 multiply-adds that each read one weight. Natively the JIT removes most bounds checks anyway; in the browser every one of them is an extra instruction, so this matters more there.

### Same answer, bit for bit

`MathF.FusedMultiplyAdd(w, 0, sum)` is exactly `sum`, so leaving out a zero term changes nothing. Every output still adds its remaining terms in the order `i = 0, 1, 2, ...` with the same fused operation, so level 3's scores are identical to level 1's. The 10-class layer is padded to one tile of 16 outputs with weights and biases of 0; the six extra columns are computed and never read.

### The numbers

| | Multiply-adds per sample | Independent sums | Time per sample |
|---|---|---|---|
| Level 1 | 118,016 | 1 | ≈ 240 µs (an interface call per multiply-add) |
| Level 2 | 118,016 | 4 | ≈ 24 µs |
| Level 3 | ≈ 32,500 | 16 | ≈ 6–7.5 µs |

Level 3 does about 3.6× less arithmetic than level 2 and does it a little faster per operation. Most of what's left is the first layer: about 185 inked pixels × 128 outputs.

### What it costs

The win depends on the data. Dense inputs (a photo with no blank background, a layer with tanh instead of ReLU) skip nothing: level 3 then only gains from its 16 independent sums, and pays for building lists that list everything. The layout is a property of the whole model now: every layer must produce a correct nonzero list, a wrong list silently gives wrong scores, and a new activation needs its own fused variant. The kernel is three times longer than level 1's loop. And a single real-time request still gets little from batching, which is why serving systems collect requests into small batches over a few milliseconds (dynamic batching) and trade a little latency for a lot of throughput.

Natively, the next step would be SIMD: System.Numerics vectors can do several of those 16 sums per instruction. The browser's WebAssembly runtime runs such code slower than plain scalar loops, so this lesson stops at what pays off everywhere: fewer operations, and independent ones.
