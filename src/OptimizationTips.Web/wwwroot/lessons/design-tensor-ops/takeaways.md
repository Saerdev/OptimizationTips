## Takeaways

- **An operator on a tensor is a whole loop.** `a * b + c` on arrays is two passes over memory and two temporaries the size of the data. Count the operators in an expression and you've counted its passes.
- **Element-wise math is limited by memory, not arithmetic.** One multiply per element is nearly free; reading and writing 1 MB is not. Measure an element-wise kernel in bytes moved.
- **Large temporaries are the worst kind of garbage.** Arrays over 85 KB live on the large object heap and are only reclaimed by full collections. Write into buffers you own (`out=`, in-place methods, scratch tensors allocated once).
- **Fuse chains of element-wise operations.** One loop that does every operation per element reads each input once and keeps intermediates in registers. This is what `torch.compile`, XLA and fused optimizers do for you.
- **Element-wise fusion doesn't change the answer.** The operations per element stay in the same order, so results are bit-identical. Fusing reductions (sums, means, norms) does reorder additions; compare those with a tolerance.
- **Keep the per-element work to the math.** A delegate call, an enumerator step or a shape check per element costs several times a multiply. Generic `Map`/`Zip` helpers are great for writing code and terrible inside hot loops: hot operators get their own plain loops.

### What this design costs you

The operator-overloaded `Tensor` is the better *interface*: any formula is a one-liner, nothing aliases, and a new optimizer is a handful of lines anyone can check against the paper. The fused kernel is the opposite: specific to AdamW, longer, and every variation (Lion, gradient clipping, a different epsilon placement) needs its own kernel. In-place operations sit in between and bring their own bug class: overwriting a buffer something else still needs.

Real frameworks keep both: you write level 1, and a compiler or a library of hand-fused kernels runs level 3. Do the same in your own code: keep the composable operators for exploration and for code that runs rarely, and fuse only the loops a profiler shows are hot.

### When *not* to bother

For small tensors (a few thousand elements) the temporaries stay in cache and the allocations are tiny; operator overloads are fine. If you already use a framework, don't hand-fuse: turn on its fused optimizer or compiler instead. And if the step runs once a second next to a forward pass that takes a minute, it isn't your bottleneck.

The fused loop is also the right shape for SIMD (System.Numerics vectors, 8 or 16 floats per instruction), which gives a further big win in native .NET. This lesson stops before that step because the browser's WebAssembly runtime runs those vector types slower than plain scalar code.
