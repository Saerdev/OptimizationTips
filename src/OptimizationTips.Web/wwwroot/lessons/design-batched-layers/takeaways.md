## Takeaways

- **Keep interfaces out of the inner loop.** `IReadOnlyList<float>` is a good parameter type for a caller and a bad one for a loop: every `input[i]` is a call the JIT can't inline. A batch type built on a plain `float[]` pays for the flexibility once per batch instead of once per multiply-add.
- **A lone dot product is a chain.** `sum += w * x` in a loop can't go faster than one step per multiply-add latency (3 to 5 cycles), however much arithmetic the CPU could do in parallel. Count dependency chains, not just operations.
- **Batches create independent work.** Many samples through the same layer are many independent sums. Interleave them and the CPU overlaps their latencies; that's most of why batched inference is faster.
- **Load once, use many times.** In a batched loop each weight is fetched once for the whole batch, so the model is read once per batch instead of once per sample. Level 3 goes further: each input value feeds 16 outputs' sums. On big models that's the difference between streaming from RAM and running from cache.
- **The cheapest multiply-add is the one you skip.** Blank pixels and ReLU outputs are exactly 0, often more than half of them. Listing the nonzeros once and looping over that list cut level 3's arithmetic by about 3.6×.
- **Pick the loop order that lets you skip.** An output-driven loop has to visit every input; an input-driven loop can jump over the zero ones. The weight layout follows the loop: input-major tiles of 16 outputs.
- **Reorder across computations, not within them.** Each sample's sum is still added in the same order with the same operation, and a zero term adds exactly nothing, so none of the changes touched the results. Splitting one sum into partial sums would.

### What this design costs you

`float[] Forward(float[] input)` is the friendliest interface a layer can have: one sample in, one result out, no shared state, trivially testable, safe to call from anywhere. The batched interface returns buffers the layer owns and overwrites, the final design puts a second contract on every layer (a correct list of nonzeros) and fuses the activation into `Dense`, and needs remainder or padding handling everywhere. A new layer type is much more work to write correctly, and the speed now depends on how sparse the data happens to be.

For an online service that scores one request at a time, the per-sample design is the right call; batching only helps if you have the samples to batch. Keep the per-sample API as a thin wrapper (a batch of one) if both use cases matter, and reach for a real inference runtime (ONNX Runtime, ML.NET, a BLAS-backed library) before hand-writing kernels like level 3. Those runtimes also use SIMD (in .NET, System.Numerics vectors), a native-only step: the browser's WebAssembly runtime runs it slower than plain scalar loops.

### When *not* to bother

A model that scores a few hundred items a minute doesn't need any of this. If the layers are big matrix multiplies already handled by a BLAS library or a framework, give *it* batches and let it do the blocking. Skip the zero-skipping when the inputs are dense (photos, embeddings, tanh activations): building the lists then costs more than it saves. And measure where the time goes first: in many real pipelines, feature extraction or I/O around the model costs more than the model.
