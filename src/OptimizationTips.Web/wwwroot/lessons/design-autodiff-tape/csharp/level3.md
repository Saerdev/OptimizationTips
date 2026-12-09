### Flatten the graph into a tape

A graph of objects stores two kinds of information: what each node *is* (its operation and inputs) and what it *holds* (its value and gradient). A **tape** stores both in parallel arrays, one row per operation:

| Row | `ops` | `left` | `right` | `Data` | `Grad` |
|---|---|---|---|---|---|
| 0, 1, 2 | `Leaf` | -1 | -1 | w₀, w₁, b of the first neuron | ∂loss/∂w₀, ... |
| 337, 338 | `Leaf` | -1 | -1 | x₀, x₁ of sample 0 | |
| 340 | `Mul` | 0 | 337 | w₀ · x₀ | ∂loss/∂row 340 |
| 341 | `Add` | 2 | 340 | b + w₀ · x₀ | ... |
| 342 | `Mul` | 1 | 338 | w₁ · x₁ | ... |
| 343 | `Add` | 341 | 342 | b + w₀ · x₀ + w₁ · x₁ | ... |
| 344 | `Relu` | 343 | -1 | the neuron's output | ... |

A "value" is now just an `int`: its row number. `tape.Mul(a, b)` appends a row and returns its index. `Neuron` holds `int[] Weights` instead of `Value[]`, and the model code reads the same as before, just with `tape.Add(activation, tape.Mul(Weights[i], x[i]))` instead of operators.

Because rows are appended in the order the operations run, every row comes after its inputs: **the tape is already topologically sorted**. No sort, no `HashSet`, ever. Forward is a loop from the first row to the last, backward a loop from the last to the first, each with a `switch` on the op code:

```csharp
case Op.Mul:
    grad[a] += data[b] * g;
    grad[b] += data[a] * g;
    break;
```

Like level 2, the mini-batch is recorded once and replayed every step.

### Same answer, bit for bit

Creation order isn't the same order as level 1's depth-first sort, but it doesn't need to be: every node receives its gradient contributions from the same parents in the same relative order (sample 0's before sample 1's, and so on), so every `+=` happens in the same sequence. The switch cases are the closures' formulas, character for character.

### Why it's faster

| | Level 2 | Level 3 |
|---|---|---|
| A node | an object with two delegates and a captured closure | a row in five arrays |
| Per node, per pass | an indirect call, 4–5 scattered loads | a predictable `switch`, sequential loads |
| Memory for the graph | ≈ 4 MB of objects | ≈ 21,000 rows × 25 bytes ≈ 525 KB |

The loops read `ops`, `left`, `right` and `Data` front to back, so the hardware prefetcher streams them in; all five arrays together are about half a megabyte, small enough to stay in the CPU's caches between steps. The `switch` compiles to a jump table, and since the tape is mostly long runs of `Mul`, `Add`, `Mul`, `Add`, the branch predictor guesses it well.

This is how serious automatic differentiation systems are built: Stan's and Adept's C++ tapes, JAX's jaxprs (a flat list of primitive equations), and PyTorch's autograd graph itself, whose nodes are C++ structs walked by a loop, not Python objects.

### What it costs

The engine is now a closed set of op codes. Every operation needs an entry in the enum, a recording method, a case in `Forward` and a case in `Backward`, and those four places must agree. The change request at the end of this lesson makes that concrete. You also lose the easy debugging of level 1, where you could inspect a `Value` and see its children; here you have row numbers. And like level 2, it's a static graph.
