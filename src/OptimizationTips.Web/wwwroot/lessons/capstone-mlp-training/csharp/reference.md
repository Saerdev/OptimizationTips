### How the reference does it

The reference trains the same network on the same data with the same arithmetic, and prints exactly the same losses and accuracy. It replaces the toolkit with three `Dense` layers that own flat arrays (weights, biases, gradients) and a training loop that writes the forward and backward passes out by hand, a batch at a time. It runs in about **6.3–6.5 ms** natively at the default size, against about **240–260 ms** for the starting code: roughly **37–40×**.

Most of that comes from the first five fixes, which remove work the toolkit adds around the arithmetic. The last three make the arithmetic itself cheaper: blocks of results kept in registers, and not multiplying by the zeros that ReLU produces. Here they are roughly in order of impact, with what the starting code does per training sample.

**1. A new tensor for every operation (allocation pressure, kernel fusion).** Every operator returns a fresh tensor, every node allocates a zero gradient, and every gradient update is `Grad = Grad + something`, which allocates the sum *and* the something. The biggest are weight-sized: for the 64 × 64 layer alone, each sample allocates `Wᵀ`, the outer product `aᵀ · grad`, and the new `W.Grad`, three arrays of 4,096 doubles. Counting all of them, one sample allocates about **145 KB**, so one training run at the default size allocates about **450 MB**, all of it garbage within microseconds. Allocating means zeroing memory, and the garbage collector runs again and again. The reference allocates its buffers once, before the first epoch, and updates gradients **in place**.

**2. Transposes and outer products that are only there for the shapes (loop order).** The backward pass of `MatMul` builds `Bᵀ` and `Aᵀ` as real copies so it can call `MatMul` again, and `Aᵀ · C.Grad` with a one-row A is an outer product computed as a matrix product with an inner loop of length 1. The reference builds no transposes at all: the input gradient `dIn[i] = Σ dOut[o] · W[i, o]` reads row i of W, which is already contiguous, and the outer product is written as what it is: `GradW[i, o] += input[i] * dOut[o]`.

**3. The graph, rebuilt for every sample (tapes instead of graphs).** Every sample creates 10 new `Node` objects, each with a closure and a zero gradient tensor, plus a `HashSet` and a `List` for the topological sort, and calls each closure through a delegate. The network never changes shape, so the order is always the same: layer 3, ReLU, layer 2, ReLU, layer 1. The reference writes that order down as straight-line code. That's the extreme version of a tape: no recording at all, because the "program" is fixed.

**4. Delegates and indexers in every element operation.** `Map` and the operators call a `Func<double, double>` per element; `MatMul` reads both inputs through the `[row, col]` indexer, computing `row * Cols + col` and checking bounds on every access. The reference walks flat arrays with pointers and spells out ReLU in the loop that stores the layer's output.

**5. Copies in the data loader (views instead of copies).** Every epoch the loader creates a new `Sample` per training example: a copy of the features, a new one-hot array, two tensors. The reference copies the training set into one flat array once, and a batch is just a range of the shuffled index array; the label is compared directly instead of building a one-hot vector.

**6. Per-sample backward, batch-sized work (batched computation).** In the starting code every sample adds its contribution into every gradient element separately: load the gradient, add, store, 5,000 times per sample. The reference runs the forward pass for the whole batch, then the backward pass **layer by layer for the whole batch**: `AccumulateGradients` loads 16 gradient elements into local variables, adds the contributions of all 32 samples, and stores them once.

**7. Register blocks (loop order, multiple accumulators).** Every inner loop computes a block of results at once in local variables: 16 outputs of a layer, 16 gradient elements, 8 input gradients (4 for the 4-class output layer). Each number loaded from memory (an input, a weight, a gradient) is used 8 or 16 times instead of once, and the sums are independent, so the CPU works on all of them at the same time instead of waiting for each addition to finish before starting the next. The forward pass walks the weight rows in memory order (the i-k-j order from the matrix-multiply lesson). The bias, ReLU and the list of non-zero results (fix 8) are handled while the block is still in local variables, not in separate passes over the arrays.

**8. Skipping the zeros ReLU produces.** About half of each hidden layer's outputs are zero after ReLU, and so is about half of its gradient (ReLU's mask zeroes it wherever the output was zero). Multiplying by those zeros is wasted work. Each kernel lists, per sample, the positions of its results that aren't zero as it stores them (no branches: always write the position, and only advance when the value isn't zero), and the next kernel's inner loops run over that list. The input gradient goes one step further: wherever the activation below was zero, the mask would zero the result anyway, so those inputs aren't computed at all. That roughly halves the multiply-adds and cut the reference's time by about a fifth.

### Same result, to the last bit

The reference changes how the work is organised, never which numbers are added in which order:

- Every output of a layer starts at 0 and adds `input[i] * W[i, o]` for i = 0, 1, 2, ..., then the bias. That's what `Tensor.MatMul` followed by `+` does. Blocking **across outputs** (each local variable is a different output, and each still adds over i in order) keeps that order exactly; splitting one sum over i into several partial sums would not.
- Every gradient element adds the samples' contributions in batch order, as the per-sample `Backward()` calls did.
- Skipping a zero term doesn't change a sum: `x + 0` is `x`, and every sum here starts at +0, which adding a zero of either sign leaves at +0.
- No `Math.FusedMultiplyAdd`: a fused multiply-add rounds once instead of twice, which is more accurate, and different.
- The softmax, the logarithm and the update `W - Grad * (rate / count)` use the same operations in the same order.

A "faster but slightly different" version would have been easier, and in practice fine: training is noisy anyway, and PyTorch on two GPUs doesn't agree to the last bit either. Matching exactly is what lets the benchmark prove nothing else changed.

### What a real framework does

PyTorch avoids most of this cost by working on **whole batches** per operation (one `matmul` for 32 samples instead of 32 tiny ones), with kernels written in C++ and BLAS, a memory allocator that reuses buffers, and an autograd tape recorded once per step rather than per sample. Its overhead is per *operation*, so a tiny network on a CPU is still dominated by it; that's why `torch.compile`, TorchScript and ONNX Runtime fuse operations and plan memory ahead of time. The reference is what those compilers produce, written by hand for one network. Natively, those libraries would also use SIMD (one instruction on 4 or 8 numbers at a time); the reference doesn't, because the browser's WebAssembly runtime runs System.Numerics vectors slower than plain scalar code.
