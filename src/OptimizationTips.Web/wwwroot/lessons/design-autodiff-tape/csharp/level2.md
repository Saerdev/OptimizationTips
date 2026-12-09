### Build the graph once, replay it

The structure change is to separate **defining** the computation from **running** it. Every `Value` now gets a second closure, `Forward`, that recomputes its `Data` from its children's current values. A new `Graph` class takes the loss node, does the topological sort **once**, and keeps the order in an array:

```csharp
public void Forward()  { foreach (var node in order) node.Forward(); }
public void Backward()
{
    foreach (var node in order) node.Grad = 0;
    Output.Grad = 1;
    for (int i = order.Length - 1; i >= 0; i--) order[i].Backward();
}
```

`Trainer.Run` builds the mini-batch graph a single time, with **placeholder leaves** for the 32 inputs and targets. Each step copies the next batch into the placeholders, calls `graph.Forward()` and `graph.Backward()`, and updates the weights. This is the static-graph design of TensorFlow 1 (`tf.placeholder`, `session.run`), and the same idea as `torch.jit.trace` and CUDA graphs: record once, replay many times.

The model code (`Neuron`, `Layer`, `Mlp`) didn't change at all. It's simply called once instead of 25 times.

### Same answer, bit for bit

The graph has the same shape every step, so the one-time sort produces exactly the order level 1 computed each step, and the closures do exactly the same arithmetic in the same order. The losses and weights match level 1 to the last bit.

### What it buys

| Per step | Level 1 | Level 2 |
|---|---|---|
| Objects allocated | ~82,000 (≈ 4 MB) | **0** |
| Topological sort | 21,000 `HashSet` adds + recursion | **none** |
| Closure calls | ~21,000 | ~42,000 (forward and backward) |

No allocations means no garbage collections, and no sorting means no hashing. What's left is the replay itself.

### What it costs

You lose dynamic control flow. If the model had an `if` that depended on the data (stop early when a value is small, a loop until convergence), a recorded graph would replay whatever branch was taken when it was built. That's the main reason PyTorch's eager mode won over TensorFlow 1: debugging and dynamic models are far easier when the graph is rebuilt each time. Here the model is static, so nothing is lost.

### What's left

Every node is still an object somewhere on the heap, reached through a reference in `order`, and every step makes two **indirect calls** per node through delegates the JIT can't inline. Each call does one or two multiply-adds, and before it can, the CPU has to load the node, its delegate, the closure object and the children it captured: four or five scattered memory reads for two floating-point operations.
