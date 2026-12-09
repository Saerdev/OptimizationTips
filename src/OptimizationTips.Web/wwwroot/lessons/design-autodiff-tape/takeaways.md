## Takeaways

- **Overhead is per node, work is per element.** A graph of objects is fine when each node is a matrix multiply on a million numbers. When each node is one scalar multiply, the node *is* the cost: four allocations, a hash-set entry and an indirect call for two flops.
- **Don't rebuild what doesn't change.** The training graph had the same shape every step. Record it once, keep the topological order, and replay it with new inputs (placeholders, `torch.jit`, CUDA graphs).
- **Creation order is a topological order.** If you record operations as they run, every operation comes after its inputs, and the reverse of the recording order is a valid order for backward. No sort needed.
- **Graphs become arrays.** Op codes, operand indices, values and gradients in parallel arrays turn graph traversal into two loops over memory the prefetcher can stream: a tape.
- **Index handles replace references.** A value is a row number. That makes the graph compact, cache-friendly and trivially copyable, at the price of readable object graphs in the debugger.
- **Same operations, same order, same bits.** The tape reproduces the object graph exactly because every gradient receives its contributions in the same sequence. Check that property when you rewrite numerical code.

### What this design costs you

The `Value` class is the more *open* design. A new operation is one self-contained method: its forward math and its derivative closure side by side, and nothing else in the engine changes. Any control flow in the model just works, because the graph is rebuilt every step. You can stop in the debugger and look at a node's inputs. That's why micrograd is the best way to *learn* autodiff and why PyTorch's eager mode feels so natural.

The tape is a closed set of op codes spread across an enum and two switches, and it records a fixed computation. When models are dynamic, or when each operation is a large tensor operation so the per-node overhead is negligible, the graph of objects is the right call. Frameworks get both by keeping the object API for users and compiling to a flat representation underneath.

### When *not* to bother

If each node is a tensor operation over thousands of elements, the bookkeeping is noise; optimize the kernels instead (see the tensor lesson). For a model you fit once, interactively, micrograd-style code is clearer and fast enough. And if you're in a framework already, use its tracing or compilation (`torch.compile`, `jax.jit`) rather than writing a tape yourself.
